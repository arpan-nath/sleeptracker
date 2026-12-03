namespace sleeptracker.Models;

public class SleepEntry
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string RecordedTimeZoneId { get; set; } = "UTC";
    public TimeOnly Bedtime { get; set; }
    public TimeOnly WakeTime { get; set; }
    public int SleepOnsetMinutes { get; set; }
    public int Awakenings { get; set; }
    public int QualityRating { get; set; }
    public int RefreshmentRating { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}
