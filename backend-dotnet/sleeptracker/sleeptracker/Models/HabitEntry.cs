namespace sleeptracker.Models;

public class HabitEntry
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string RecordedTimeZoneId { get; set; } = "UTC";
    public TimeOnly? CaffeineLastTime { get; set; }
    public int AlcoholDrinks { get; set; }
    public int ScreenMinutesBeforeBed { get; set; }
    public int ExerciseMinutes { get; set; }
    public int StressLevel { get; set; }
    public int NapMinutes { get; set; }
    public string? Notes { get; set; }
}
