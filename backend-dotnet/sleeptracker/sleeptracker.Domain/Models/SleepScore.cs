namespace sleeptracker.Models;

public class SleepScore
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public DateOnly Date { get; set; }
    public int DurationScore { get; set; }
    public int QualityScore { get; set; }
    public int RoutineScore { get; set; }
    public int TotalScore { get; set; }
    public string ComponentsJson { get; set; } = string.Empty;
    public int HabitScore { get; set; }
}
