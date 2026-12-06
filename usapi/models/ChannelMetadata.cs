using System.ComponentModel.DataAnnotations;

public sealed class ChannelMetadata
{
    [Key, StringLength(450)]
    public string TvgId { get; set; } = string.Empty;

    [StringLength(8)]
    public string Country { get; set; } = string.Empty;

    [StringLength(500)]
    public string Network { get; set; } = string.Empty;

    [StringLength(2_048)]
    public string Website { get; set; } = string.Empty;

    [StringLength(4_000)]
    public string AltNamesJson { get; set; } = "[]";

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
