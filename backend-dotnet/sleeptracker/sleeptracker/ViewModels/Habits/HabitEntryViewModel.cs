// ViewModels/Habits/HabitEntryViewModel.cs — une journée de l'historique des habitudes
namespace sleeptracker.Models.ViewModels.Habits;

public class HabitEntryViewModel
{
    public int Id { get; init; }
    public DateOnly Date { get; init; }
    public string? RecordedTimeZoneId { get; init; }
    public DateTimeOffset? DisplayCaffeineLastTime { get; init; }
    public TimeOnly? CaffeineLastTime { get; init; }
    public int AlcoholDrinks { get; init; }
    public int ScreenMinutesBeforeBed { get; init; }
    public int ExerciseMinutes { get; init; }
    public int StressLevel { get; init; }
    public int NapMinutes { get; init; }
    public string? Notes { get; init; }

    /// <summary>SleepScore.HabitScore de la même date (0-100, informatif) ; null tant qu'il n'est pas calculé.</summary>
    public int? HabitScore { get; init; }
}
