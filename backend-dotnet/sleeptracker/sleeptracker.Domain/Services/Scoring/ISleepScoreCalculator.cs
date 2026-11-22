// Services/Scoring/ISleepScoreCalculator.cs — calcul pur du Score de Sommeil (sans base, sans HttpContext, sans horloge).
using sleeptracker.Models;

namespace sleeptracker.Services.Scoring;

public interface ISleepScoreCalculator
{
    /// <summary>
    /// Calcule le score d'une nuit. Mêmes entrées → même résultat, toujours.
    /// </summary>
    /// <param name="night">La nuit à noter (Date = date du réveil).</param>
    /// <param name="routineEntries">
    /// Les nuits de l'utilisateur autour de cette date. Seules celles de la fenêtre de régularité
    /// (Routine.WindowDays jours se terminant à night.Date, incluse) sont retenues ; la nuit notée y est toujours comptée.
    /// </param>
    /// <param name="targetSleepHours">Objectif d'heures de sommeil de l'utilisateur (AppUser.TargetSleepHours).</param>
    /// <param name="habit">La HabitEntry de la même date, ou null s'il n'y en a pas.</param>
    ScoreResult Calculate(SleepEntry night, IEnumerable<SleepEntry> routineEntries, decimal targetSleepHours, HabitEntry? habit);
}
