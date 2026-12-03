// ViewModels/Tracking/SleepEntryViewModel.cs — une nuit de l'historique
namespace sleeptracker.Models.ViewModels.Tracking;

public class SleepEntryViewModel
{
    public int Id { get; init; }
    public DateOnly Date { get; init; }
    public string? RecordedTimeZoneId { get; init; }
    public DateTimeOffset? DisplayBedtime { get; init; }
    public DateTimeOffset? DisplayWakeTime { get; init; }
    public TimeOnly Bedtime { get; init; }
    public TimeOnly WakeTime { get; init; }
    public int SleepOnsetMinutes { get; init; }
    public int Awakenings { get; init; }
    public int QualityRating { get; init; }
    public int RefreshmentRating { get; init; }
    public string? Notes { get; init; }

    /// <summary>Durée réelle de sommeil, calculée par le service.</summary>
    public int ActualSleepMinutes { get; init; }

    /// <summary>SleepScore.TotalScore de la nuit (0-100) ; null tant qu'il n'est pas calculé.</summary>
    public int? TotalScore { get; init; }
}
