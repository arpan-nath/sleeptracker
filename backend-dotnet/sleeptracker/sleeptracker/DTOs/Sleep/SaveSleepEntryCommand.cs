// DTOs/Sleep/SaveSleepEntryCommand.cs — nuit à créer ou modifier, reçue par ISleepTrackingService.SaveAsync
namespace sleeptracker.DTOs.Sleep;

/// <summary>Valeurs validées par le service avant toute écriture.</summary>
/// <param name="Id">Null pour une nouvelle nuit, renseigné pour une modification.</param>
/// <param name="Date">Date du réveil.</param>
public sealed record SaveSleepEntryCommand(
    int? Id,
    DateOnly Date,
    TimeOnly Bedtime,
    TimeOnly WakeTime,
    int SleepOnsetMinutes,
    int Awakenings,
    int QualityRating,
    int RefreshmentRating,
    string? Notes);
