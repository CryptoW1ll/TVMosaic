using System.Text.RegularExpressions;

public sealed class M3uPlaylistParser
{
    private static readonly Regex AttributePattern = new(
        "([\\w-]+)=\"(.*?)\"",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex QualitySuffixPattern = new(
        @"\s*\(\d+p\)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public IReadOnlyList<Channel> Parse(string playlist)
    {
        var lines = playlist.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
        var records = new List<Channel>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < lines.Length; index++)
        {
            var metadata = lines[index].Trim();
            if (!metadata.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase)) continue;

            var urlIndex = index + 1;
            while (urlIndex < lines.Length && string.IsNullOrWhiteSpace(lines[urlIndex])) urlIndex++;
            if (urlIndex >= lines.Length) continue;

            var streamUrl = lines[urlIndex].Trim();
            if (streamUrl.StartsWith('#') || !Uri.TryCreate(streamUrl, UriKind.Absolute, out _)) continue;

            var nameSeparator = metadata.IndexOf(',');
            if (nameSeparator < 0) continue;

            var attributes = AttributePattern.Matches(metadata)
                .Cast<Match>()
                .GroupBy(match => match.Groups[1].Value, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.Last().Groups[2].Value, StringComparer.OrdinalIgnoreCase);
            var tvgId = attributes.GetValueOrDefault("tvg-id");
            var key = string.IsNullOrWhiteSpace(tvgId) ? $"url:{streamUrl}" : tvgId;
            if (!keys.Add(key)) continue;

            var playlistCategories = (attributes.GetValueOrDefault("group-title") ?? string.Empty)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            records.Add(new Channel
            {
                TvgId = key.Length <= 450 ? key : key[..450],
                Name = QualitySuffixPattern.Replace(metadata[(nameSeparator + 1)..].Trim(), string.Empty),
                Logo = attributes.GetValueOrDefault("tvg-logo") ?? string.Empty,
                Category = playlistCategories.FirstOrDefault() ?? "General",
                Url = streamUrl,
                PlaylistCategories = playlistCategories,
            });
        }

        return records;
    }
}
