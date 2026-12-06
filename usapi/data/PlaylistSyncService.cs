using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

public sealed class PlaylistSyncService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<PlaylistOptions> _options;
    private readonly M3uPlaylistParser _parser;
    private readonly ChannelMetadataService _metadataService;
    private readonly ILogger<PlaylistSyncService> _logger;

    public PlaylistSyncService(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        IOptions<PlaylistOptions> options,
        M3uPlaylistParser parser,
        ChannelMetadataService metadataService,
        ILogger<PlaylistSyncService> logger)
    {
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _options = options;
        _parser = parser;
        _metadataService = metadataService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var refreshInterval = TimeSpan.FromHours(Math.Max(1, _options.Value.RefreshHours));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SyncOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Playlist synchronization failed; existing channels were kept.");
            }

            try
            {
                await Task.Delay(refreshInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task SyncOnceAsync(CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("playlist");
        var playlist = await client.GetStringAsync(_options.Value.Url, cancellationToken);
        var records = _parser.Parse(playlist);

        if (records.Count == 0)
        {
            _logger.LogWarning("Playlist returned no valid channels; existing channels were kept.");
            return;
        }

        var upstreamMetadata = await _metadataService.FetchAsync(cancellationToken);

        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChannelDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var existingChannels = await db.Channels.ToListAsync(cancellationToken);
        var existingMetadata = await db.ChannelMetadata
            .AsNoTracking()
            .ToDictionaryAsync(item => item.TvgId, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var assignments = await db.ChannelCategoryAssignments.ToListAsync(cancellationToken);
        var legacyOverrides = await db.ChannelCategoryOverrides
            .AsNoTracking()
            .ToDictionaryAsync(item => item.TvgId, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var moderationByTvgId = await db.ChannelModerations
            .AsNoTracking()
            .ToDictionaryAsync(item => item.TvgId, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var existingByTvgId = existingChannels
            .GroupBy(channel => channel.TvgId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var duplicateChannels = existingChannels
            .GroupBy(channel => channel.TvgId, StringComparer.OrdinalIgnoreCase)
            .SelectMany(group => group.Skip(1))
            .ToList();
        var incomingIds = records.Select(channel => channel.TvgId).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var record in records)
        {
            if (moderationByTvgId.TryGetValue(record.TvgId, out var moderation)
                && moderation.Action == ChannelModerationAction.Deleted)
            {
                if (existingByTvgId.TryGetValue(record.TvgId, out var deletedChannel))
                    db.Channels.Remove(deletedChannel);
                continue;
            }

            UpstreamChannelMetadata? metadata = null;
            upstreamMetadata?.TryGetValue(ChannelMetadataService.NormalizeId(record.TvgId), out metadata);
            if (metadata is null && existingMetadata.TryGetValue(record.TvgId, out var savedMetadata))
                metadata = ToUpstreamMetadata(record.TvgId, savedMetadata);

            var channelCategories = GetEffectiveCategories(record, metadata, assignments, legacyOverrides);
            record.Category = channelCategories[0];

            if (existingByTvgId.TryGetValue(record.TvgId, out var existing))
            {
                existing.Name = record.Name;
                existing.Logo = record.Logo;
                existing.Category = record.Category;
                existing.Url = record.Url;
            }
            else
            {
                db.Channels.Add(record);
                existingByTvgId[record.TvgId] = record;
            }

            await UpsertMetadataAsync(db, record.TvgId, metadata, upstreamMetadata is not null, cancellationToken);
            ApplyAssignments(db, assignments, legacyOverrides, record.TvgId, channelCategories, metadata, record.PlaylistCategories);
        }

        var staleChannels = existingChannels
            .Where(channel => !incomingIds.Contains(channel.TvgId))
            .Concat(duplicateChannels)
            .DistinctBy(channel => channel.ChannelId)
            .ToList();
        db.Channels.RemoveRange(staleChannels);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Synchronized {ChannelCount} channels and refreshed metadata-backed categories.", records.Count);
    }

    private static IReadOnlyList<string> GetEffectiveCategories(
        Channel record,
        UpstreamChannelMetadata? metadata,
        IReadOnlyCollection<ChannelCategoryAssignment> assignments,
        IReadOnlyDictionary<string, ChannelCategoryOverride> legacyOverrides)
    {
        var manualCategories = assignments
            .Where(item => item.TvgId.Equals(record.TvgId, StringComparison.OrdinalIgnoreCase) && !item.IsAutomatic)
            .Select(item => item.Category)
            .Concat(legacyOverrides.TryGetValue(record.TvgId, out var legacy) && !legacy.IsAutomatic
                ? new[] { legacy.Category }
                : Array.Empty<string>())
            .Select(ChannelCategoryClassifier.NormalizeCategory)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return manualCategories.Length > 0
            ? manualCategories
            : ChannelCategoryClassifier.GetSuggestedCategories(record, metadata);
    }

    private static void ApplyAssignments(
        ChannelDbContext db,
        ICollection<ChannelCategoryAssignment> assignments,
        IReadOnlyDictionary<string, ChannelCategoryOverride> legacyOverrides,
        string tvgId,
        IReadOnlyList<string> categories,
        UpstreamChannelMetadata? metadata,
        IReadOnlyList<string> playlistCategories)
    {
        var existing = assignments
            .Where(item => item.TvgId.Equals(tvgId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var hasManual = existing.Any(item => !item.IsAutomatic)
            || (legacyOverrides.TryGetValue(tvgId, out var legacy) && !legacy.IsAutomatic);
        var source = metadata?.Categories?.Count > 0
            ? "Metadata"
            : playlistCategories.Count > 0
                ? "Playlist"
                : "Heuristic";

        if (!hasManual)
        {
            foreach (var automatic in existing.Where(item => item.IsAutomatic && !categories.Contains(item.Category, StringComparer.OrdinalIgnoreCase)).ToList())
            {
                db.ChannelCategoryAssignments.Remove(automatic);
                assignments.Remove(automatic);
            }

            foreach (var category in categories)
            {
                var assignment = existing.FirstOrDefault(item => item.IsAutomatic && item.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
                if (assignment is null)
                {
                    assignment = new ChannelCategoryAssignment
                    {
                        TvgId = tvgId,
                        Category = category,
                        Source = source,
                        IsAutomatic = true,
                    };
                    db.ChannelCategoryAssignments.Add(assignment);
                    assignments.Add(assignment);
                }
                else
                {
                    assignment.Source = source;
                    assignment.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }
        }

        var effectiveAssignments = assignments
            .Where(item => item.TvgId.Equals(tvgId, StringComparison.OrdinalIgnoreCase)
                && (hasManual ? !item.IsAutomatic : true))
            .ToList();
        foreach (var assignment in effectiveAssignments)
            assignment.IsPrimary = assignment.Category.Equals(categories[0], StringComparison.OrdinalIgnoreCase);
    }

    private static async Task UpsertMetadataAsync(
        ChannelDbContext db,
        string tvgId,
        UpstreamChannelMetadata? metadata,
        bool fetchedFreshMetadata,
        CancellationToken cancellationToken)
    {
        if (!fetchedFreshMetadata || metadata is null) return;

        var existing = await db.ChannelMetadata.SingleOrDefaultAsync(item => item.TvgId == tvgId, cancellationToken);
        var altNames = metadata.AltNames ?? new List<string>();
        var altNamesJson = JsonSerializer.Serialize(altNames.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase));
        if (existing is null)
        {
            db.ChannelMetadata.Add(new ChannelMetadata
            {
                TvgId = tvgId,
                Country = metadata.Country?.Trim().ToUpperInvariant() ?? string.Empty,
                Network = metadata.Network?.Trim() ?? string.Empty,
                Website = metadata.Website?.Trim() ?? string.Empty,
                AltNamesJson = altNamesJson,
            });
        }
        else
        {
            existing.Country = metadata.Country?.Trim().ToUpperInvariant() ?? string.Empty;
            existing.Network = metadata.Network?.Trim() ?? string.Empty;
            existing.Website = metadata.Website?.Trim() ?? string.Empty;
            existing.AltNamesJson = altNamesJson;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }
    }

    private static UpstreamChannelMetadata ToUpstreamMetadata(string tvgId, ChannelMetadata metadata)
    {
        return new UpstreamChannelMetadata
        {
            Id = tvgId,
            Country = metadata.Country,
            Network = metadata.Network,
            Website = metadata.Website,
            AltNames = JsonSerializer.Deserialize<List<string>>(metadata.AltNamesJson) ?? new List<string>(),
        };
    }
}
