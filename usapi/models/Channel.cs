using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

public sealed class Channel
{
    [Key]
    public int ChannelId { get; set; }

    [Required, StringLength(450)]
    public string TvgId { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Name { get; set; } = string.Empty;

    [StringLength(2_048)]
    public string Logo { get; set; } = string.Empty;

    [Required, StringLength(250)]
    public string Category { get; set; } = string.Empty;

    [Required, StringLength(2_048)]
    public string Url { get; set; } = string.Empty;

    [NotMapped]
    public IReadOnlyList<string> Categories { get; set; } = Array.Empty<string>();

    [NotMapped]
    public string Country { get; set; } = string.Empty;

    [NotMapped]
    public string Network { get; set; } = string.Empty;

    [NotMapped]
    public string Website { get; set; } = string.Empty;

    [NotMapped]
    public IReadOnlyList<string> AltNames { get; set; } = Array.Empty<string>();

    [NotMapped, JsonIgnore]
    public IReadOnlyList<string> PlaylistCategories { get; set; } = Array.Empty<string>();
}
