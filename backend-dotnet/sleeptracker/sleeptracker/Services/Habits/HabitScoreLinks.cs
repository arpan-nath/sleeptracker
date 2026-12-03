// Services/Habits/HabitScoreLinks.cs — liens habitudes → score (évolution #55). Calcul pur et déterministe :
// pour chaque habitude, Score de Sommeil moyen des nuits avec et sans l'habitude, avec un minimum de nuits de chaque
// côté. Une journée d'habitudes D est associée à la nuit qui suit, datée D + 1 (HabitNight, comme les expériences
// personnelles #56). Il s'agit d'une association, jamais d'une cause.
using System.Globalization;
using sleeptracker.DTOs.Habits;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Habits;

/// <param name="Key">Identifiant stable (voir <see cref="HabitLinkDto.Key"/>).</param>
/// <param name="Threshold">Seuil affiché, en texte invariant.</param>
/// <param name="IsPresent">La journée présente-t-elle l'habitude ?</param>
public sealed record HabitLinkDefinition(string Key, string Threshold, Func<HabitEntry, bool> IsPresent);

public static class HabitScoreLinks
{
    /// <summary>Fenêtre analysée, aujourd'hui compris (comme la plus longue période du tableau de bord).</summary>
    public const int WindowDays = 90;

    /// <summary>Nuits exigées avec ET sans l'habitude : sous ce seuil, aucune moyenne n'est donnée.</summary>
    public const int MinimumNightsPerSide = 5;

    /// <summary>Écart (points sur 100) sous lequel la différence n'est pas jugée nette.</summary>
    public const decimal SimilarThreshold = 3m;

    /// <summary>Activité physique comptée à partir de cette durée (même seuil que l'expérience « daily-exercise » du #56).</summary>
    public const int ExerciseMinMinutes = 30;

    /// <summary>Stress élevé à partir de ce niveau (moitié haute de l'échelle 1-10).</summary>
    public const int HighStressMinLevel = 6;

    public const string LateCaffeine = "late-caffeine";
    public const string Alcohol = "alcohol";
    public const string Screens = "screens";
    public const string Exercise = "exercise";
    public const string HighStress = "high-stress";
    public const string LongNap = "long-nap";

    /// <summary>
    /// Habitudes comparées. Les seuils de la caféine, des écrans et des siestes sont ceux des pénalités du score
    /// d'habitudes (Scoring:Habits), pour que la page reste cohérente avec ce score.
    /// </summary>
    public static IReadOnlyList<HabitLinkDefinition> Definitions(HabitScoringOptions habits)
    {
        var inv = CultureInfo.InvariantCulture;
        return
        [
            new(LateCaffeine, habits.CaffeineCutoff.ToString("HH:mm", inv),
                h => h.CaffeineLastTime is { } last && last > habits.CaffeineCutoff),
            new(Alcohol, "1", h => h.AlcoholDrinks >= 1),
            new(Screens, habits.ScreenModerateMinMinutes.ToString(inv),
                h => h.ScreenMinutesBeforeBed >= habits.ScreenModerateMinMinutes),
            new(Exercise, ExerciseMinMinutes.ToString(inv), h => h.ExerciseMinutes >= ExerciseMinMinutes),
            new(HighStress, HighStressMinLevel.ToString(inv), h => h.StressLevel >= HighStressMinLevel),
            new(LongNap, habits.NapMaxMinutes.ToString(inv), h => h.NapMinutes > habits.NapMaxMinutes)
        ];
    }

    /// <summary>Première nuit de la fenêtre qui se termine <paramref name="today"/>.</summary>
    public static DateOnly WindowStart(DateOnly today) => today.AddDays(-(WindowDays - 1));

    /// <summary>Fenêtre de la page Habitudes : les <see cref="WindowDays"/> nuits jusqu'à <paramref name="today"/>.</summary>
    public static HabitLinksDto Compute(
        IReadOnlyCollection<(HabitEntry Habit, int Score)> nights, HabitScoringOptions habits, DateOnly today) =>
        Compute(nights, habits, WindowStart(today), today);

    /// <summary>
    /// Associe chaque journée d'habitudes au score de la nuit qui suit (<see cref="HabitNight.NightAfter"/>).
    /// Une journée sans nuit notée le lendemain est ignorée.
    /// </summary>
    public static List<(HabitEntry Habit, int Score)> Pair(
        IEnumerable<HabitEntry> habitDays, IReadOnlyDictionary<DateOnly, int> scoresByNight) =>
        habitDays
            .Where(h => h.Date < DateOnly.MaxValue && scoresByNight.ContainsKey(HabitNight.NightAfter(h.Date)))
            .Select(h => (h, scoresByNight[HabitNight.NightAfter(h.Date)]))
            .ToList();

    /// <param name="nights">Journées d'habitudes et Score de Sommeil (0-100) de la nuit qui suit, nuits dans la fenêtre.</param>
    /// <param name="firstNight">Première nuit de la fenêtre (date du réveil).</param>
    /// <param name="lastNight">Dernière nuit de la fenêtre (date du réveil).</param>
    public static HabitLinksDto Compute(
        IReadOnlyCollection<(HabitEntry Habit, int Score)> nights, HabitScoringOptions habits,
        DateOnly firstNight, DateOnly lastNight)
    {
        var links = Definitions(habits)
            .Select((definition, index) => (Link: Compare(definition, nights), Index: index))
            .OrderBy(x => x.Link.Status == HabitLinkStatus.Insufficient)
            .ThenByDescending(x => Math.Abs(x.Link.Difference ?? 0m))
            .ThenBy(x => x.Index)
            .Select(x => x.Link)
            .ToList();

        return new HabitLinksDto(firstNight, lastNight, lastNight.DayNumber - firstNight.DayNumber + 1, nights.Count,
            MinimumNightsPerSide, SimilarThreshold, links);
    }

    private static HabitLinkDto Compare(HabitLinkDefinition definition, IReadOnlyCollection<(HabitEntry Habit, int Score)> nights)
    {
        var with = nights.Where(n => definition.IsPresent(n.Habit)).Select(n => n.Score).ToList();
        var without = nights.Where(n => !definition.IsPresent(n.Habit)).Select(n => n.Score).ToList();

        if (with.Count < MinimumNightsPerSide || without.Count < MinimumNightsPerSide)
            return new(definition.Key, definition.Threshold, with.Count, without.Count, null, null, null,
                HabitLinkStatus.Insufficient);

        var averageWith = Round((decimal)with.Average());
        var averageWithout = Round((decimal)without.Average());
        var difference = averageWith - averageWithout;
        var status = Math.Abs(difference) < SimilarThreshold ? HabitLinkStatus.Similar
            : difference > 0 ? HabitLinkStatus.Higher
            : HabitLinkStatus.Lower;
        return new(definition.Key, definition.Threshold, with.Count, without.Count, averageWith, averageWithout,
            difference, status);
    }

    private static decimal Round(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
}
