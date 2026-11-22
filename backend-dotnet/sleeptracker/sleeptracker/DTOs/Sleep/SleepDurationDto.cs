// DTOs/Sleep/SleepDurationDto.cs — calcul brut de la durée réelle, en minutes (le formatage « 7 h 25 » reste dans les vues)
namespace sleeptracker.DTOs.Sleep;

public sealed record SleepDurationDto
{
    /// <summary>Temps au lit : lever − coucher.</summary>
    public int TimeInBedMinutes { get; init; }
    public int SleepOnsetMinutes { get; init; }
    public int Awakenings { get; init; }
    /// <summary>Minutes retirées par réveil.</summary>
    public int MinutesPerAwakening { get; init; }
    /// <summary>Durée réelle ; 0 ou moins si les valeurs saisies sont incohérentes.</summary>
    public int ActualSleepMinutes { get; init; }
    /// <summary>Objectif de l'utilisateur (AppUser.TargetSleepHours), en minutes.</summary>
    public int TargetMinutes { get; init; }
    /// <summary>Durée réelle − objectif (négatif = sous l'objectif).</summary>
    public int GapMinutes { get; init; }
}
