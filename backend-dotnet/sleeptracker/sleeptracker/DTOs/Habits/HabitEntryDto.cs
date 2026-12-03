// DTOs/Habits/HabitEntryDto.cs — une journée d'habitudes renvoyée par IHabitService, avec son score d'habitudes
namespace sleeptracker.DTOs.Habits;

public sealed record HabitEntryDto
{
    public int Id { get; init; }
    public DateOnly Date { get; init; }
    public string RecordedTimeZoneId { get; init; } = "UTC";
    public DateTimeOffset? DisplayCaffeineLastTime { get; init; }
    /// <summary>Heure de la dernière caféine ; null = pas de caféine ce jour-là.</summary>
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
