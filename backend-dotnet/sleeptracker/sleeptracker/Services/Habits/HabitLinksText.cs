// Services/Habits/HabitLinksText.cs — libellés des habitudes comparées et formulation sans IA des liens habitudes →
// score (évolution #55). Le texte reprend seulement les chiffres calculés par HabitScoreLinks et rappelle qu'il s'agit
// d'une association (rappel AssociationNoticeKey, toujours affiché sous le texte). Repli quand l'IA est absente ou échoue.
using System.Globalization;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Services.Habits;

public static class HabitLinksText
{
    /// <summary>Nombre d'habitudes reprises dans la formulation : les plus grands écarts.</summary>
    public const int MaxHighlights = 2;

    /// <summary>Rappel affiché sous toute formulation, IA comprise (page Razor et client React).</summary>
    public const string AssociationNoticeKey =
        "This is an association observed in your own entries, not a cause or a medical diagnosis.";

    /// <summary>Libellé court de l'habitude, avec son seuil (« Caféine après 14:00 »).</summary>
    public static string Label(IStringLocalizer localizer, HabitLinkDto link) => link.Key switch
    {
        HabitScoreLinks.LateCaffeine => localizer["Caffeine after {0}", Clock(link.Threshold)].Value,
        HabitScoreLinks.Alcohol => localizer["Alcohol (1 drink or more)"].Value,
        HabitScoreLinks.Screens => localizer["Screens {0} min or more before bed", link.Threshold].Value,
        HabitScoreLinks.Exercise => localizer["Exercise {0} min or more", link.Threshold].Value,
        HabitScoreLinks.HighStress => localizer["Stress {0}/10 or more", link.Threshold].Value,
        HabitScoreLinks.LongNap => localizer["Nap over {0} min", link.Threshold].Value,
        _ => link.Key
    };

    /// <summary>Moyenne sur 100, toujours à une décimale (« 74,0 » à côté de « 69,4 »), dans la culture de l'interface.</summary>
    public static string Score(decimal? value) =>
        value?.ToString("0.0", CultureInfo.CurrentCulture) ?? "—";

    /// <summary>Écart absolu en points, à une décimale au plus.</summary>
    public static string Points(decimal? difference) =>
        difference is { } d ? Math.Abs(d).ToString("0.#", CultureInfo.CurrentCulture) : "—";

    /// <summary>Formulation sans IA : null si aucune habitude n'a assez de nuits des deux côtés.</summary>
    public static string? Fallback(IStringLocalizer localizer, HabitLinksDto links)
    {
        if (!links.HasComparisons) return null;

        var highlights = links.Habits
            .Where(h => h.Status is HabitLinkStatus.Higher or HabitLinkStatus.Lower)
            .Take(MaxHighlights)
            .Select(h => localizer[h.Status == HabitLinkStatus.Higher
                    ? "After days marked “{0}”, your average Sleep Score is {1}/100, {2} points higher than after other days ({3}/100)."
                    : "After days marked “{0}”, your average Sleep Score is {1}/100, {2} points lower than after other days ({3}/100).",
                Label(localizer, h), Score(h.AverageWith), Points(h.Difference), Score(h.AverageWithout)].Value)
            .ToList();

        if (highlights.Count == 0)
            highlights.Add(localizer["None of the compared habits goes with a difference of {0} points or more in your average Sleep Score.",
                Points(links.SimilarThreshold)].Value);

        return string.Join(' ', highlights);
    }

    internal static string Clock(string threshold) =>
        TimeOnly.TryParseExact(threshold, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time.ToString("t", CultureInfo.CurrentCulture)
            : threshold;
}
