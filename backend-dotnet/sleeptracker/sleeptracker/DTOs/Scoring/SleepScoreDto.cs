namespace sleeptracker.DTOs.Scoring;

/// <summary>
/// Instantané d'un score enregistré, sans navigation Identity ni entité suivie par EF Core.
/// ComponentsJson conserve le détail et la version du barème, ainsi que la disponibilité du score d'habitudes.
/// </summary>
public sealed record SleepScoreDto(
    int Id,
    DateOnly Date,
    int DurationScore,
    int QualityScore,
    int RoutineScore,
    int TotalScore,
    int HabitScore,
    string ComponentsJson);
