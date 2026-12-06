using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

public sealed record ChannelPreflightSnapshot(
    string Status,
    int Total,
    int Checked,
    int Valid,
    int Invalid);

public sealed class ChannelPreflightService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(30);
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _runLock = new();
    private Task? _runTask;

    public ChannelPreflightService(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public void Start(IReadOnlyCollection<Channel> channels)
    {
        _ = StartValidation(GetUrls(channels));
    }

    public async Task EnsureFreshAsync(
        IReadOnlyCollection<Channel> channels,
        CancellationToken cancellationToken)
    {
        var urls = GetUrls(channels);

        while (true)
        {
            var runTask = StartValidation(urls);
            if (runTask is null) return;

            await runTask.WaitAsync(cancellationToken);

            if (urls.All(IsFresh)) return;
        }
    }

    public ChannelPreflightSnapshot GetSnapshot(IReadOnlyCollection<Channel> channels)
    {
        var entries = channels
            .Select(channel => GetEntry(channel.Url))
            .ToArray();
        var checkedCount = channels.Select((channel, index) =>
            !IsSupportedUrl(channel.Url) || entries[index] is not null).Count(isChecked => isChecked);
        var validCount = entries.Count(entry => entry?.IsValid == true);
        var invalidCount = checkedCount - validCount;
        var running = _runTask is { IsCompleted: false };
        var complete = !running && checkedCount == channels.Count;

        return new ChannelPreflightSnapshot(
            complete ? "complete" : running ? "running" : "pending",
            channels.Count,
            checkedCount,
            validCount,
            invalidCount);
    }

    public IReadOnlyList<Channel> GetValidChannels(IEnumerable<Channel> channels)
    {
        return channels
            .Select(GetPlayableChannel)
            .Where(channel => channel is not null)
            .Cast<Channel>()
            .ToList();
    }

    public Channel? GetValidChannel(Channel channel) => GetPlayableChannel(channel);

    private Channel? GetPlayableChannel(Channel channel)
    {
        var entry = GetEntry(channel.Url);
        if (entry?.IsValid != true) return null;
        if (string.IsNullOrWhiteSpace(entry.PlaybackUrl)
            || string.Equals(entry.PlaybackUrl, channel.Url, StringComparison.Ordinal))
            return channel;

        return new Channel
        {
            ChannelId = channel.ChannelId,
            TvgId = channel.TvgId,
            Name = channel.Name,
            Logo = channel.Logo,
            Category = channel.Category,
            Url = entry.PlaybackUrl,
        };
    }

    private Task? StartValidation(IReadOnlyCollection<string> urls)
    {
        lock (_runLock)
        {
            if (urls.All(IsFresh)) return null;
            if (_runTask is { IsCompleted: false }) return _runTask;

            _runTask = ValidateAsync(urls);
            return _runTask;
        }
    }

    private async Task ValidateAsync(IReadOnlyCollection<string> urls)
    {
        var client = _httpClientFactory.CreateClient("preflight");

        await Parallel.ForEachAsync(
            urls,
            new ParallelOptions { MaxDegreeOfParallelism = 32 },
            async (url, cancellationToken) =>
            {
                var result = await IsAvailableAsync(client, url, cancellationToken);
                _cache[url] = new CacheEntry(result.IsValid, result.PlaybackUrl, DateTimeOffset.UtcNow);
            });
    }

    private static async Task<ProbeResult> IsAvailableAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        if (!IsSupportedUrl(url)) return ProbeResult.Invalid;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("application/vnd.apple.mpegurl, application/x-mpegURL, video/*, */*");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            if (!response.IsSuccessStatusCode) return ProbeResult.Invalid;

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (string.Equals(mediaType, "text/html", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mediaType, "application/xml", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mediaType, "text/xml", StringComparison.OrdinalIgnoreCase))
                return ProbeResult.Invalid;

            if (response.Content.Headers.ContentLength == 0) return ProbeResult.Invalid;

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[64 * 1_024];
            var bytesRead = await stream.ReadAsync(buffer, timeout.Token);
            if (bytesRead == 0) return ProbeResult.Invalid;

            var prefix = Encoding.UTF8.GetString(buffer, 0, bytesRead).TrimStart();
            if (LooksLikeErrorResponse(prefix)) return ProbeResult.Invalid;

            var isHls = mediaType?.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) == true
                || url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase);

            if (!isHls) return ProbeResult.Valid(url);
            if (!IsUsableHlsPlaylist(prefix)) return ProbeResult.Invalid;

            return GetHlsProbeResult(prefix, url);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ProbeResult.Invalid;
        }
        catch (HttpRequestException)
        {
            return ProbeResult.Invalid;
        }
        catch (IOException)
        {
            return ProbeResult.Invalid;
        }
    }

    private static IReadOnlyCollection<string> GetUrls(IEnumerable<Channel> channels)
    {
        return channels
            .Select(channel => channel.Url)
            .Where(IsSupportedUrl)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool LooksLikeErrorResponse(string prefix)
    {
        return prefix.StartsWith("<html", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("<!doctype", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("{\"error", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("{\"message", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("[\"error", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("{", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("[", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("access denied", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("forbidden", StringComparison.OrdinalIgnoreCase)
            || prefix.StartsWith("not found", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUsableHlsPlaylist(string prefix)
    {
        return prefix.Contains("#EXTM3U", StringComparison.OrdinalIgnoreCase)
            && (prefix.Contains("#EXTINF:", StringComparison.OrdinalIgnoreCase)
                || prefix.Contains("#EXT-X-PART:", StringComparison.OrdinalIgnoreCase)
                || prefix.Contains("#EXT-X-STREAM-INF:", StringComparison.OrdinalIgnoreCase));
    }

    private static ProbeResult GetHlsProbeResult(string playlist, string sourceUrl)
    {
        var audioGroups = ParseHlsAudioGroups(playlist);
        var variants = ParseHlsVariants(playlist, sourceUrl);
        if (variants.Count == 0) return ProbeResult.Valid(sourceUrl);

        var compatibleVariant = variants
            .Where(variant => IsH264Aac(variant.Codecs, variant.AudioGroup, audioGroups))
            .OrderByDescending(variant => variant.Bandwidth)
            .FirstOrDefault();

        if (compatibleVariant is not null)
        {
            var playbackUrl = compatibleVariant.AudioGroup is null
                ? compatibleVariant.Url
                : sourceUrl;
            return ProbeResult.Valid(playbackUrl);
        }

        var hasExplicitCodecs = variants.Any(variant => !string.IsNullOrWhiteSpace(variant.Codecs));
        return hasExplicitCodecs ? ProbeResult.Invalid : ProbeResult.Valid(sourceUrl);
    }

    private static IReadOnlyDictionary<string, string> ParseHlsAudioGroups(string playlist)
    {
        var groups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in playlist.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var metadata = line.Trim();
            if (!metadata.StartsWith("#EXT-X-MEDIA:", StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(GetHlsAttribute(metadata[(metadata.IndexOf(':') + 1)..], "TYPE"), "AUDIO", StringComparison.OrdinalIgnoreCase)) continue;

            var groupId = GetHlsAttribute(metadata[(metadata.IndexOf(':') + 1)..], "GROUP-ID");
            var codecs = GetHlsAttribute(metadata[(metadata.IndexOf(':') + 1)..], "CODECS");
            if (!string.IsNullOrWhiteSpace(groupId) && !string.IsNullOrWhiteSpace(codecs))
                groups[groupId] = codecs;
        }

        return groups;
    }

    private static IReadOnlyList<HlsVariant> ParseHlsVariants(string playlist, string sourceUrl)
    {
        var lines = playlist.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
        var variants = new List<HlsVariant>();

        for (var index = 0; index < lines.Length; index++)
        {
            var attributesLine = lines[index].Trim();
            if (!attributesLine.StartsWith("#EXT-X-STREAM-INF:", StringComparison.OrdinalIgnoreCase)) continue;

            var uriLine = lines
                .Skip(index + 1)
                .Select(line => line.Trim())
                .FirstOrDefault(line => line.Length > 0 && !line.StartsWith('#'));
            if (uriLine is null || !Uri.TryCreate(new Uri(sourceUrl), uriLine, out var variantUri)) continue;

            var attributes = attributesLine[(attributesLine.IndexOf(':') + 1)..];
            var codecs = GetHlsAttribute(attributes, "CODECS");
            var audioGroup = GetHlsAttribute(attributes, "AUDIO");
            var bandwidth = int.TryParse(GetHlsAttribute(attributes, "BANDWIDTH"), out var parsedBandwidth)
                ? parsedBandwidth
                : 0;
            variants.Add(new HlsVariant(variantUri.AbsoluteUri, codecs, audioGroup, bandwidth));
        }

        return variants;
    }

    private static string? GetHlsAttribute(string attributes, string name)
    {
        var match = Regex.Match(
            attributes,
            $@"(?:^|,){Regex.Escape(name)}=(?:""(?<quoted>[^""]*)""|(?<plain>[^,]*))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success
            ? (match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["plain"].Value).Trim()
            : null;
    }

    private static bool IsH264Aac(
        string? codecs,
        string? audioGroup,
        IReadOnlyDictionary<string, string> audioGroups)
    {
        var codecList = codecs?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? Array.Empty<string>();
        var hasH264 = codecList.Any(codec => codec.StartsWith("avc1", StringComparison.OrdinalIgnoreCase)
            || codec.StartsWith("avc3", StringComparison.OrdinalIgnoreCase));
        var hasAac = codecList.Any(codec => codec.StartsWith("mp4a.40", StringComparison.OrdinalIgnoreCase))
            || (audioGroup is not null
                && audioGroups.TryGetValue(audioGroup, out var groupCodecs)
                && groupCodecs.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Any(codec => codec.StartsWith("mp4a.40", StringComparison.OrdinalIgnoreCase)));
        return hasH264 && hasAac;
    }

    private CacheEntry? GetEntry(string? url)
    {
        return IsSupportedUrl(url) && _cache.TryGetValue(url!, out var entry) && IsFresh(entry)
            ? entry
            : null;
    }

    private bool IsFresh(string url) => _cache.TryGetValue(url, out var entry) && IsFresh(entry);

    private static bool IsFresh(CacheEntry entry) => DateTimeOffset.UtcNow - entry.CheckedAt < CacheLifetime;

    private static bool IsSupportedUrl(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase));
    }

    private sealed record CacheEntry(bool IsValid, string? PlaybackUrl, DateTimeOffset CheckedAt);
    private sealed record HlsVariant(string Url, string? Codecs, string? AudioGroup, int Bandwidth);
    private sealed record ProbeResult(bool IsValid, string? PlaybackUrl)
    {
        public static ProbeResult Invalid { get; } = new(false, null);
        public static ProbeResult Valid(string playbackUrl) => new(true, playbackUrl);
    }
}
