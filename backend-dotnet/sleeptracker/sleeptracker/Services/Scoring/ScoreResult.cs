// Services/Scoring/ScoreResult.cs — résultat du calculateur et détail enregistré dans SleepScore.ComponentsJson.
// Que des records et des types valeur : deux résultats identiques sont égaux (==), ce qui sert aux tests de déterminisme.
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace sleeptracker.Services.Scoring;

public sealed record ScoreResult(
    int DurationScore,
    int QualityScore,
    int RoutineScore,
    int TotalScore,
    int HabitScore,
    ScoreDetails Details)
{
    /// <summary>Détail sérialisé pour SleepScore.ComponentsJson.</summary>
    public string ToComponentsJson() => JsonSerializer.Serialize(Details, ScoreDetails.JsonOptions);
}

/// <summary>Valeurs intermédiaires du calcul (arrondies à 2 décimales pour la lecture ; le calcul ne les réutilise pas).</summary>
public sealed record ScoreDetails(
    string Version,
    DateOnly Date,
    DurationDetails Duration,
    QualityDetails Quality,
    RoutineDetails Routine,
    HabitDetails Habits)
{
    // camelCase ; accents gardés tels quels (« données insuffisantes ») plutôt qu'échappés en \u00e9.
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };
}

public sealed record DurationDetails(
    decimal TimeInBedMinutes,
    decimal ActualSleepMinutes,
    decimal TargetSleepMinutes,
    decimal DeviationMinutes,
    decimal Points);

public sealed record QualityDetails(
    decimal SubjectivePoints,
    decimal EfficiencyPercent,
    decimal EfficiencyPoints,
    decimal RefreshmentPoints,
    decimal Points);

public sealed record RoutineDetails(
    DateOnly WindowStart,
    DateOnly WindowEnd,
    int Nights,
    bool InsufficientData,
    string? Note,
    decimal? BedtimeStdDevMinutes,
    decimal? WakeTimeStdDevMinutes,
    decimal? BedtimePoints,
    decimal? WakeTimePoints,
    decimal Points);

/// <summary>Pénalités du score d'habitudes (null quand aucune HabitEntry n'existe pour la date).</summary>
public sealed record HabitDetails(
    bool HabitScoreAvailable,
    decimal? CaffeinePenalty,
    decimal? AlcoholPenalty,
    decimal? ScreenPenalty,
    decimal? StressPenalty,
    decimal? NapPenalty,
    decimal? ExercisePenalty);
