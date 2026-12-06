using System.ComponentModel.DataAnnotations;

public enum ChannelModerationAction
{
    Hidden = 0,
    Blocked = 1,
    Deleted = 2,
}

public sealed class ChannelModeration
{
    [Key]
    public int ModerationId { get; set; }

    [Required, StringLength(450)]
    public string TvgId { get; set; } = string.Empty;

    public ChannelModerationAction Action { get; set; } = ChannelModerationAction.Hidden;

    [Required, StringLength(100)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(2_000)]
    public string Details { get; set; } = string.Empty;

    public int ReportCount { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
