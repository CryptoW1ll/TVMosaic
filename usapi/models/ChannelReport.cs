using System.ComponentModel.DataAnnotations;

public sealed class ChannelReport
{
    [Key]
    public int ReportId { get; set; }

    [Required, StringLength(450)]
    public string TvgId { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(2_000)]
    public string Details { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
