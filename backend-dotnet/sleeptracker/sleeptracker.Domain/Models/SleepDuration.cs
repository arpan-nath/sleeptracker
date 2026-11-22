// Models/SleepDuration.cs — résultat brut du calcul de la durée réelle, en minutes (la mise en forme reste dans le web).
namespace sleeptracker.Models;

/// <summary>Durée réelle = (lever − coucher) − endormissement − réveils × minutes par réveil, et objectif de l'utilisateur.</summary>
/// <param name="TimeInBedMinutes">Temps au lit : lever − coucher.</param>
/// <param name="MinutesPerAwakening">Minutes retirées par réveil.</param>
/// <param name="ActualSleepMinutes">Durée réelle ; 0 ou moins si les valeurs saisies sont incohérentes.</param>
/// <param name="TargetMinutes">Objectif de l'utilisateur (AppUser.TargetSleepHours), en minutes.</param>
public sealed record SleepDuration(
    int TimeInBedMinutes,
    int SleepOnsetMinutes,
    int Awakenings,
    int MinutesPerAwakening,
    int ActualSleepMinutes,
    int TargetMinutes)
{
    /// <summary>Durée réelle − objectif (négatif = sous l'objectif).</summary>
    public int GapMinutes => ActualSleepMinutes - TargetMinutes;
}
