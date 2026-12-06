public sealed class PlaylistOptions
{
    public const string SectionName = "Playlist";

    public string Url { get; set; } = "https://iptv-org.github.io/iptv/index.m3u";

    public string MetadataUrl { get; set; } = "https://iptv-org.github.io/api/channels.json";

    public int RefreshHours { get; set; } = 6;
}
