using System.ComponentModel.DataAnnotations;

public sealed class ChannelCategoryOverride
{
    [Key]
    public int CategoryOverrideId { get; set; }

    [Required, StringLength(450)]
    public string TvgId { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Category { get; set; } = string.Empty;

    public bool IsAutomatic { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
