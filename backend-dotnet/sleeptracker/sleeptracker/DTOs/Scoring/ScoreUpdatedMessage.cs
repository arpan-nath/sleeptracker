// DTOs/Scoring/ScoreUpdatedMessage.cs — score d'une date après un recalcul, envoyé à l'utilisateur concerné.
namespace sleeptracker.DTOs.Scoring;

/// <summary>
/// Score de la nuit <paramref name="Date"/> après recalcul. Tous les scores sont null quand la nuit n'existe plus
/// (son score a été supprimé).
/// </summary>
/// <param name="Date">Date de la nuit (date du réveil).</param>
/// <param name="CalculatedAt">Moment du recalcul (UTC).</param>
public sealed record ScoreUpdatedMessage(
    DateOnly Date,
    int? TotalScore,
    int? DurationScore,
    int? QualityScore,
    int? RoutineScore,
    int? HabitScore,
    DateTimeOffset CalculatedAt)
{
    public bool Removed => TotalScore is null;
}
