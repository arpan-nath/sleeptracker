// Services/Reports/ReportText.cs — libellés communs à la page « Mes rapports » et au PDF, pour qu'ils disent la même chose.
using System.Globalization;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Habits;

namespace sleeptracker.Services.Reports;

public static class ReportText
{
    public static string FileName(DateOnly start, DateOnly end) =>
        string.Create(CultureInfo.InvariantCulture, $"sleeptrack-report-{start:yyyy-MM-dd}-{end:yyyy-MM-dd}.pdf");

    /// <summary>« Du 10 au 16 octobre 2026 ».</summary>
    public static string Range(IStringLocalizer localizer, DateOnly start, DateOnly end) =>
        localizer["From {0} to {1}", LongDate(localizer, start), LongDate(localizer, end)];

    /// <summary>« 10 octobre 2026 », « 10 de octubre de 2026 » : le format lui-même est traduit.</summary>
    public static string LongDate(IStringLocalizer localizer, DateTime date) =>
        date.ToString(localizer["d MMMM yyyy"].Value, CultureInfo.CurrentCulture);

    public static string LongDate(IStringLocalizer localizer, DateOnly date) =>
        date.ToString(localizer["d MMMM yyyy"].Value, CultureInfo.CurrentCulture);

    public static string? HabitScore(IStringLocalizer localizer, ReportHabitScoreDto? score) => score switch
    {
        null => null,
        { AverageScore: null } => localizer["No Habit Score is available for this period."].Value,
        { ScoredDays: 1 } => localizer["Average Habit Score: {0}/100 from 1 logged day.", HabitLinksText.Score(score.AverageScore)].Value,
        _ => localizer["Average Habit Score: {0}/100 from {1} logged days.", HabitLinksText.Score(score.AverageScore), score.ScoredDays].Value
    };

    /// <summary>Propose une seule expérience, d'après l'écart le plus défavorable parmi les habitudes testables.</summary>
    public static string? HabitSuggestion(IStringLocalizer localizer, HabitLinksDto links)
    {
        var habit = links.Habits.Where(h => h.Status == HabitLinkStatus.Lower
                && h.Key is HabitScoreLinks.LateCaffeine or HabitScoreLinks.Alcohol or HabitScoreLinks.Screens)
            .MinBy(h => h.Difference);
        return habit?.Key switch
        {
            HabitScoreLinks.LateCaffeine => localizer["Try avoiding caffeine after {0} for a few days, then compare your Sleep Scores in SleepTrack.",
                HabitLinksText.Clock(habit.Threshold)].Value,
            HabitScoreLinks.Alcohol => localizer["Try a few days without alcohol, then compare your Sleep Scores in SleepTrack."].Value,
            HabitScoreLinks.Screens => localizer["Try keeping screen time before bed below {0} minutes for a few days, then compare your Sleep Scores in SleepTrack.",
                habit.Threshold].Value,
            _ => null
        };
    }

    /// <summary>Origine du texte : rédigé par l'IA, ou texte de démonstration (aucun fournisseur d'IA configuré).</summary>
    public static string Source(IStringLocalizer localizer, string source) =>
        source == ReportRecommendationsDto.DemoSource
            ? localizer["Demonstration text written from your scores (no AI provider configured)"]
            : localizer["Written by AI from your scores"];

    /// <summary>
    /// Comme <see cref="Source(IStringLocalizer, string)"/>, mais dit honnêtement quand le résumé a été reconstitué par
    /// SleepTrack faute de texte de l'IA dans la langue courante (issue #104).
    /// </summary>
    public static string Source(IStringLocalizer localizer, ReportRecommendationsDto recommendations) =>
        recommendations.SummaryFromScores
            ? localizer["Summary written by SleepTrack from your scores: the AI text exists only in the report's original language."]
            : Source(localizer, recommendations.Source);

    public static string Disclaimer(IStringLocalizer localizer, string source) =>
        source == ReportRecommendationsDto.DemoSource
            ? localizer["SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack."]
            : localizer["SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack; the AI only summarises it."];
}
