using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

public sealed class ChannelMetadataService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<PlaylistOptions> _options;
    private readonly ILogger<ChannelMetadataService> _logger;

    public ChannelMetadataService(
        IHttpClientFactory httpClientFactory,
        IOptions<PlaylistOptions> options,
        ILogger<ChannelMetadataService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
    }

    public async Task<IReadOnlyDictionary<string, UpstreamChannelMetadata>?> FetchAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Value.MetadataUrl)) return null;

        try
        {
            var client = _httpClientFactory.CreateClient("metadata");
            await using var stream = await client.GetStreamAsync(_options.Value.MetadataUrl, cancellationToken);
            var records = await JsonSerializer.DeserializeAsync<List<UpstreamChannelMetadata>>(stream, cancellationToken: cancellationToken)
                ?? new List<UpstreamChannelMetadata>();

            return records
                .Where(record => !string.IsNullOrWhiteSpace(record.Id))
                .GroupBy(record => NormalizeId(record.Id!), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(exception, "Channel metadata could not be refreshed; the last successful metadata was kept.");
            return null;
        }
    }

    public static string NormalizeId(string tvgId)
    {
        var atIndex = tvgId.IndexOf('@');
        return (atIndex >= 0 ? tvgId[..atIndex] : tvgId).Trim();
    }
}

public sealed class UpstreamChannelMetadata
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("alt_names")]
    public List<string>? AltNames { get; set; }

    [JsonPropertyName("network")]
    public string? Network { get; set; }

    [JsonPropertyName("country")]
    public string? Country { get; set; }

    [JsonPropertyName("categories")]
    public List<string>? Categories { get; set; }

    [JsonPropertyName("website")]
    public string? Website { get; set; }
}
