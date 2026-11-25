// Services/Sleep/SleepDurationRules.cs — durée réelle d'une nuit, la même partout (suivi, tableau de bord) :
// (lever − coucher) − endormissement − réveils × 5 min. Même règle que le barème du Score de Sommeil (#14).
namespace sleeptracker.Services;

public static class SleepDurationRules
{
    public const int MinutesPerAwakening = 5;
    private const int MinutesPerDay = 24 * 60;

    /// <summary>Temps au lit. Un lever plus tôt que le coucher (ou égal) veut dire « le lendemain ».</summary>
    public static int TimeInBedMinutes(TimeOnly bedtime, TimeOnly wakeTime)
    {
        var minutes = (int)(wakeTime - bedtime).TotalMinutes;
        return minutes <= 0 ? minutes + MinutesPerDay : minutes;
    }

    /// <summary>Durée réelle ; 0 ou moins si les valeurs sont incohérentes.</summary>
    public static int ActualSleepMinutes(TimeOnly bedtime, TimeOnly wakeTime, int onset, int awakenings) =>
        TimeInBedMinutes(bedtime, wakeTime) - onset - awakenings * MinutesPerAwakening;
}
