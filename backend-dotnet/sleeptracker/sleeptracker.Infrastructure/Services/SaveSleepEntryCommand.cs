// Services/SaveSleepEntryCommand.cs — valeurs d'une nuit à créer ou modifier, déjà validées par l'appelant.
namespace sleeptracker.Services;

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
