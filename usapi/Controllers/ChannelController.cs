using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace usapi.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ChannelController : ControllerBase
{
    private readonly ChannelDbContext _context;
    private readonly ChannelPreflightService _preflight;
    private readonly ModerationOptions _moderationOptions;

    public ChannelController(
        ChannelDbContext context,
        ChannelPreflightService preflight,
        IOptions<ModerationOptions> moderationOptions)
    {
        _context = context;
        _preflight = preflight;
        _moderationOptions = moderationOptions.Value;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Channel>>> GetChannels(
        [FromQuery] string? cat,
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        var query = BuildQuery(cat, q);
        var channels = await query
            .OrderBy(channel => channel.Name)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        await _preflight.EnsureFreshAsync(channels, cancellationToken);
        return Ok(await ApplyCategoryAssignmentsAsync(_preflight.GetValidChannels(channels), cancellationToken));
    }

    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<Channel>>> SearchChannels(
        [FromQuery] string? cat,
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        return await GetChannels(cat, q, cancellationToken);
    }

    [HttpGet("preflight")]
    public async Task<ActionResult> Preflight(CancellationToken cancellationToken)
    {
        var channels = await BuildQuery(null, null)
            .OrderBy(channel => channel.Name)
            .ToListAsync(cancellationToken);

        _preflight.Start(channels);
        var snapshot = _preflight.GetSnapshot(channels);
        var validChannels = await ApplyCategoryAssignmentsAsync(_preflight.GetValidChannels(channels), cancellationToken);

        return Ok(new
        {
            snapshot.Status,
            snapshot.Total,
            snapshot.Checked,
            snapshot.Valid,
            snapshot.Invalid,
            Channels = validChannels,
        });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Channel>> GetChannel(int id, CancellationToken cancellationToken)
    {
        var channel = await BuildQuery(null, null)
            .SingleOrDefaultAsync(item => item.ChannelId == id, cancellationToken);

        if (channel is null) return NotFound();

        await _preflight.EnsureFreshAsync(new[] { channel }, cancellationToken);
        var playableChannel = _preflight.GetValidChannel(channel);
        if (playableChannel is null) return NotFound();
        var effectiveChannels = await ApplyCategoryAssignmentsAsync(new[] { playableChannel }, cancellationToken);
        return effectiveChannels[0];
    }

    private IQueryable<Channel> BuildQuery(string? category, string? search)
    {
        var query = _context.Channels
            .Where(channel => !_context.ChannelModerations.Any(moderation => moderation.TvgId == channel.TvgId));

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(channel =>
                _context.ChannelCategoryAssignments.Any(assignment =>
                    assignment.TvgId == channel.TvgId && assignment.Category == category)
                || (!_context.ChannelCategoryAssignments.Any(assignment => assignment.TvgId == channel.TvgId)
                    && channel.Category == category));
        }

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(channel => channel.Name.Contains(search));

        return query;
    }

    private async Task<IReadOnlyList<Channel>> ApplyCategoryAssignmentsAsync(
        IEnumerable<Channel> channels,
        CancellationToken cancellationToken)
    {
        var values = channels.ToList();
        var tvgIds = values.Select(channel => channel.TvgId).ToArray();
        var assignments = await _context.ChannelCategoryAssignments
            .AsNoTracking()
            .Where(assignment => tvgIds.Contains(assignment.TvgId))
            .ToListAsync(cancellationToken);
        var metadata = await _context.ChannelMetadata
            .AsNoTracking()
            .Where(item => tvgIds.Contains(item.TvgId))
            .ToDictionaryAsync(item => item.TvgId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var channel in values)
        {
            var channelAssignments = assignments
                .Where(item => item.TvgId.Equals(channel.TvgId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var manualAssignments = channelAssignments.Where(item => !item.IsAutomatic).ToList();
            var effectiveAssignments = manualAssignments.Count > 0 ? manualAssignments : channelAssignments;
            var categories = effectiveAssignments
                .Select(item => item.Category)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (categories.Length == 0) categories = new[] { ChannelCategoryClassifier.NormalizeCategory(channel.Category) };

            channel.Categories = categories;
            channel.Category = effectiveAssignments.FirstOrDefault(item => item.IsPrimary)?.Category
                ?? categories[0];

            if (metadata.TryGetValue(channel.TvgId, out var channelMetadata))
            {
                channel.Country = channelMetadata.Country;
                channel.Network = channelMetadata.Network;
                channel.Website = channelMetadata.Website;
                channel.AltNames = JsonSerializer.Deserialize<List<string>>(channelMetadata.AltNamesJson)
                    ?? new List<string>();
            }
        }

        return values;
    }

    [HttpPost("report/{tvgId}")]
    [EnableRateLimiting("channel-reports")]
    public async Task<ActionResult> ReportChannel(
        string tvgId,
        [FromBody] ReportChannelRequest request,
        CancellationToken cancellationToken)
    {
        var channel = await _context.Channels
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.TvgId == tvgId, cancellationToken);
        if (channel is null) return NotFound(new { message = "Channel was not found." });

        var reason = request.Reason?.Trim() ?? string.Empty;
        if (!AllowedReportReasons.Contains(reason, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { message = "Choose a valid report reason." });

        var details = request.Details?.Trim() ?? string.Empty;
        if (details.Length > 2_000)
            return BadRequest(new { message = "Report details must be 2,000 characters or fewer." });

        var moderation = await _context.ChannelModerations
            .SingleOrDefaultAsync(item => item.TvgId == tvgId, cancellationToken);
        if (moderation is null)
        {
            moderation = new ChannelModeration
            {
                TvgId = channel.TvgId,
                Action = ChannelModerationAction.Hidden,
                Reason = reason,
                Details = details,
                ReportCount = 1,
            };
            _context.ChannelModerations.Add(moderation);
        }
        else
        {
            moderation.ReportCount += 1;
            moderation.UpdatedAt = DateTimeOffset.UtcNow;
            moderation.Reason = reason;
            moderation.Details = details;
        }

        _context.ChannelReports.Add(new ChannelReport
        {
            TvgId = channel.TvgId,
            Reason = reason,
            Details = details,
        });
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new { channel.TvgId, status = moderation.Action.ToString() });
    }

    [HttpGet("moderation")]
    public async Task<ActionResult> GetModeration(CancellationToken cancellationToken)
    {
        if (!IsAdmin(Request)) return Unauthorized();

        var moderation = await _context.ChannelModerations
            .AsNoTracking()
            .OrderByDescending(item => item.UpdatedAt)
            .ToListAsync(cancellationToken);
        return Ok(moderation);
    }

    [HttpPost("moderation/{tvgId}/action")]
    public async Task<ActionResult> SetModerationAction(
        string tvgId,
        [FromBody] SetModerationActionRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsAdmin(Request)) return Unauthorized();
        if (!Enum.TryParse<ChannelModerationAction>(request.Action, true, out var action))
            return BadRequest(new { message = "Action must be Hidden, Blocked, or Deleted." });

        var moderation = await _context.ChannelModerations
            .SingleOrDefaultAsync(item => item.TvgId == tvgId, cancellationToken);
        if (moderation is null)
        {
            moderation = new ChannelModeration
            {
                TvgId = tvgId,
                Reason = request.Reason?.Trim() ?? "Admin moderation",
                ReportCount = 0,
            };
            _context.ChannelModerations.Add(moderation);
        }

        moderation.Action = action;
        moderation.UpdatedAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Reason)) moderation.Reason = request.Reason.Trim();

        if (action == ChannelModerationAction.Deleted)
        {
            var channel = await _context.Channels
                .SingleOrDefaultAsync(item => item.TvgId == tvgId, cancellationToken);
            if (channel is not null) _context.Channels.Remove(channel);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { tvgId, status = action.ToString() });
    }

    [HttpPost("moderation/{tvgId}/restore")]
    public async Task<ActionResult> RestoreModeration(string tvgId, CancellationToken cancellationToken)
    {
        if (!IsAdmin(Request)) return Unauthorized();

        var moderation = await _context.ChannelModerations
            .SingleOrDefaultAsync(item => item.TvgId == tvgId, cancellationToken);
        if (moderation is not null) _context.ChannelModerations.Remove(moderation);
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("category-overrides")]
    public async Task<ActionResult> GetCategoryOverrides(CancellationToken cancellationToken)
    {
        if (!IsAdmin(Request)) return Unauthorized();

        var overrides = await _context.ChannelCategoryAssignments
            .AsNoTracking()
            .OrderBy(item => item.Category)
            .ThenBy(item => item.TvgId)
            .ToListAsync(cancellationToken);
        return Ok(overrides);
    }

    [HttpPut("category-overrides/{tvgId}")]
    public async Task<ActionResult> SetCategoryOverride(
        string tvgId,
        [FromBody] SetCategoryOverrideRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsAdmin(Request)) return Unauthorized();

        IEnumerable<string?> requestedCategories = request.Categories?.Count > 0
            ? request.Categories.Cast<string?>()
            : new[] { request.Category };
        var categories = requestedCategories
            .Where(category => !string.IsNullOrWhiteSpace(category))
            .Select(ChannelCategoryClassifier.NormalizeCategory)
            .Where(category => category is not "All" and not "My List" && category.Length <= 100)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (categories.Length == 0)
            return BadRequest(new { message = "Choose at least one category, each up to 100 characters." });

        var channelExists = await _context.Channels
            .AsNoTracking()
            .AnyAsync(channel => channel.TvgId == tvgId, cancellationToken);
        if (!channelExists) return NotFound(new { message = "Channel was not found." });

        var existingManual = await _context.ChannelCategoryAssignments
            .Where(item => item.TvgId == tvgId && !item.IsAutomatic)
            .ToListAsync(cancellationToken);
        _context.ChannelCategoryAssignments.RemoveRange(existingManual);
        _context.ChannelCategoryAssignments.AddRange(categories.Select((category, index) => new ChannelCategoryAssignment
        {
            TvgId = tvgId,
            Category = category,
            Source = "Manual",
            IsAutomatic = false,
            IsPrimary = index == 0,
        }));

        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { tvgId, categories, source = "Manual" });
    }

    [HttpDelete("category-overrides/{tvgId}")]
    public async Task<ActionResult> DeleteCategoryOverride(string tvgId, CancellationToken cancellationToken)
    {
        if (!IsAdmin(Request)) return Unauthorized();

        var categoryOverrides = await _context.ChannelCategoryAssignments
            .Where(item => item.TvgId == tvgId && !item.IsAutomatic)
            .ToListAsync(cancellationToken);
        if (categoryOverrides.Count == 0) return NotFound();

        _context.ChannelCategoryAssignments.RemoveRange(categoryOverrides);
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("category-overrides/seed")]
    public async Task<ActionResult> SeedCategoryOverrides(CancellationToken cancellationToken)
    {
        if (!IsAdmin(Request)) return Unauthorized();

        var channels = await BuildQuery(null, null)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var metadata = await _context.ChannelMetadata
            .AsNoTracking()
            .ToDictionaryAsync(item => item.TvgId, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var assignments = await _context.ChannelCategoryAssignments.ToListAsync(cancellationToken);
        var added = new List<ChannelCategoryAssignment>();

        foreach (var channel in channels)
        {
            if (assignments.Any(item => item.TvgId.Equals(channel.TvgId, StringComparison.OrdinalIgnoreCase) && !item.IsAutomatic)) continue;
            var upstream = metadata.TryGetValue(channel.TvgId, out var savedMetadata)
                ? new UpstreamChannelMetadata
                {
                    Id = channel.TvgId,
                    Country = savedMetadata.Country,
                    Network = savedMetadata.Network,
                    Website = savedMetadata.Website,
                    AltNames = JsonSerializer.Deserialize<List<string>>(savedMetadata.AltNamesJson) ?? new List<string>(),
                }
                : null;
            var suggestedCategories = ChannelCategoryClassifier.GetSuggestedCategories(channel, upstream);
            foreach (var suggestedCategory in suggestedCategories)
            {
                var assignment = assignments.FirstOrDefault(item => item.TvgId.Equals(channel.TvgId, StringComparison.OrdinalIgnoreCase)
                    && item.IsAutomatic && item.Category.Equals(suggestedCategory, StringComparison.OrdinalIgnoreCase));
                if (assignment is not null) continue;
                added.Add(new ChannelCategoryAssignment
                {
                    TvgId = channel.TvgId,
                    Category = suggestedCategory,
                    Source = "Reclassified",
                    IsAutomatic = true,
                    IsPrimary = suggestedCategory.Equals(suggestedCategories[0], StringComparison.OrdinalIgnoreCase),
                });
            }
        }

        _context.ChannelCategoryAssignments.AddRange(added);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { added = added.Count, categories = added.GroupBy(item => item.Category).ToDictionary(group => group.Key, group => group.Count()) });
    }

    private bool IsAdmin(HttpRequest request)
    {
        if (string.IsNullOrWhiteSpace(_moderationOptions.AdminApiKey)) return false;
        var provided = request.Headers["X-Admin-Key"].ToString();
        var expectedBytes = Encoding.UTF8.GetBytes(_moderationOptions.AdminApiKey);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    private static readonly string[] AllowedReportReasons =
    [
        "Offline",
        "WrongContent",
        "Duplicate",
        "Inappropriate",
        "Other",
    ];

    public sealed record ReportChannelRequest(string? Reason, string? Details);
    public sealed record SetModerationActionRequest(string? Action, string? Reason);
    public sealed record SetCategoryOverrideRequest(string? Category, IReadOnlyList<string>? Categories);
}
