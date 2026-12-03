// DTOs/Sleep/SleepEntryDto.cs — une nuit renvoyée par ISleepTrackingService, avec ses valeurs calculées
namespace sleeptracker.DTOs.Sleep;

public sealed record SleepEntryDto
{
    public int Id { get; init; }
    /// <summary>Date du réveil.</summary>
    public DateOnly Date { get; init; }
    public string RecordedTimeZoneId { get; init; } = "UTC";
    public DateTimeOffset? DisplayBedtime { get; init; }
    public DateTimeOffset? DisplayWakeTime { get; init; }
    public TimeOnly Bedtime { get; init; }
    public TimeOnly WakeTime { get; init; }
    public int SleepOnsetMinutes { get; init; }
    public int Awakenings { get; init; }
    public int QualityRating { get; init; }
    public int RefreshmentRating { get; init; }
    public string? Notes { get; init; }

    /// <summary>Durée réelle de sommeil en minutes, calculée par le service.</summary>
    public int ActualSleepMinutes { get; init; }

    /// <summary>SleepScore.TotalScore de la nuit (0-100) ; null tant qu'il n'est pas calculé.</summary>
    public int? TotalScore { get; init; }
}
