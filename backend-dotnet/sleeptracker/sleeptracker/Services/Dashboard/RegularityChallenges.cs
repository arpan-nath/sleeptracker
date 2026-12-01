// Services/Dashboard/RegularityChallenges.cs — série de saisie et défis de régularité du tableau de bord (évolution #53).
// Calculés à partir des nuits existantes (aucune table) : la série compte les jours consécutifs saisis, les défis
// comparent les heures de coucher et de lever des 7 derniers jours à l'heure habituelle de l'utilisateur.
// Les défis sont fixés ici (pas de catalogue géré par un admin). Ils encouragent un rythme régulier, sans valeur médicale.
using sleeptracker.DTOs.Dashboard;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services;

public static class RegularityChallenges
{
    /// <summary>Jours examinés par les défis, se terminant aujourd'hui (inclus).</summary>
    public const int WindowDays = 7;

    public const string BedtimeKey = "bedtime";
    public const string WakeTimeKey = "wake";
    public const string WeekendKey = "weekend";

    /// <summary>Couchers dans la plage requis sur les 7 jours.</summary>
    public const int BedtimeGoal = 5;
    /// <summary>Levers dans la plage requis sur les 7 jours.</summary>
    public const int WakeTimeGoal = 5;
    /// <summary>Levers du samedi et du dimanche du dernier week-end dans la plage (le dimanche est à venir un samedi).</summary>
    public const int WeekendGoal = 2;

    private const int MinutesPerDay = 24 * 60;

    /// <summary>Nuit utile aux défis : date (date du réveil), heures de coucher et de lever.</summary>
    public readonly record struct NightTimes(DateOnly Date, TimeOnly Bedtime, TimeOnly WakeTime);

    /// <summary>
    /// Série en cours : jours consécutifs avec une nuit, jusqu'à aujourd'hui, ou jusqu'à hier si la nuit d'aujourd'hui
    /// n'est pas encore saisie (la série n'est pas perdue avant la fin de la journée). Record : plus longue série.
    /// Les dates après <paramref name="today"/> sont ignorées.
    /// </summary>
    public static EntryStreakDto Streak(IEnumerable<DateOnly> dates, DateOnly today)
    {
        var days = dates.Where(d => d <= today).Distinct().Order().ToList();
        var recordedToday = days.Count > 0 && days[^1] == today;

        var best = 0;
        var run = 0;
        DateOnly? previous = null;
        foreach (var day in days)
        {
            run = previous is { } p && p.AddDays(1) == day ? run + 1 : 1;
            best = Math.Max(best, run);
            previous = day;
        }

        // run = série qui se termine à la dernière date saisie ; elle est encore en cours si cette date est hier ou aujourd'hui
        var current = previous is { } last && last >= today.AddDays(-1) ? run : 0;
        return new EntryStreakDto(current, best, recordedToday);
    }

    /// <summary>
    /// Défis de la semaine. Heure habituelle = moyenne des heures (depuis <see cref="RoutineScoringOptions.DayStartHour"/>)
    /// sur la fenêtre de régularité du score (<see cref="RoutineScoringOptions.WindowDays"/> jours), dès
    /// <see cref="RoutineScoringOptions.MinimumNights"/> nuits. Plage = ± <see cref="RoutineScoringOptions.FullPointsMaxStdDevMinutes"/> :
    /// des heures toutes dans cette plage donnent un écart-type qui rapporte tous les points de régularité.
    /// </summary>
    public static RegularityChallengesDto Challenges(IEnumerable<NightTimes> nights, DateOnly today, RoutineScoringOptions routine)
    {
        ArgumentNullException.ThrowIfNull(routine);

        var referenceStart = today.AddDays(-(routine.WindowDays - 1));
        var windowStart = today.AddDays(-(WindowDays - 1));
        var tolerance = routine.FullPointsMaxStdDevMinutes;

        // Une nuit par date (index unique UserId + Date ; garde-fou si la source en contient plusieurs)
        var from = referenceStart < windowStart ? referenceStart : windowStart;
        var recent = nights
            .Where(n => n.Date >= from && n.Date <= today)
            .GroupBy(n => n.Date)
            .Select(g => g.First())
            .ToList();
        var reference = recent.Where(n => n.Date >= referenceStart).ToList();
        var week = recent.Where(n => n.Date >= windowStart).ToList();

        int Since(TimeOnly time) =>
            ((int)time.ToTimeSpan().TotalMinutes - routine.DayStartHour * 60 + MinutesPerDay) % MinutesPerDay;
        TimeOnly Clock(int sinceDayStart) =>
            TimeOnly.FromTimeSpan(TimeSpan.FromMinutes((sinceDayStart + routine.DayStartHour * 60) % MinutesPerDay));

        var ready = reference.Count >= routine.MinimumNights;
        int? bedMean = ready ? Mean(reference.Select(n => Since(n.Bedtime))) : null;
        int? wakeMean = ready ? Mean(reference.Select(n => Since(n.WakeTime))) : null;

        bool Near(int minutes, int? mean) => mean is { } m && Math.Abs(minutes - m) <= tolerance;
        var bedOk = week.Count(n => Near(Since(n.Bedtime), bedMean));
        var wakeOk = week.Count(n => Near(Since(n.WakeTime), wakeMean));
        // Dernier week-end seulement (samedi le plus récent et son dimanche) : un samedi, le dimanche précédent appartient
        // à un autre week-end et ne compte pas.
        var saturday = today.AddDays(-(((int)today.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7));
        var weekendOk = week.Count(n => (n.Date == saturday || n.Date == saturday.AddDays(1)) && Near(Since(n.WakeTime), wakeMean));

        RegularityChallengeDto Item(string key, int achieved, int goal, int? mean) =>
            new(key, Math.Min(achieved, goal), goal, achieved >= goal, mean is { } m ? Clock(m) : null);

        return new RegularityChallengesDto(
            ready, WindowDays, tolerance, routine.MinimumNights, routine.WindowDays,
            [
                Item(BedtimeKey, bedOk, BedtimeGoal, bedMean),
                Item(WakeTimeKey, wakeOk, WakeTimeGoal, wakeMean),
                Item(WeekendKey, weekendOk, WeekendGoal, wakeMean)
            ]);
    }

    private static int Mean(IEnumerable<int> values) =>
        (int)Math.Round(values.Average(), MidpointRounding.AwayFromZero);
}
