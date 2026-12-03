// Services/Reports/Ai/DemoAiReportWriter.cs — texte de démonstration, sans IA, en développement et dans les tests
// seulement (fournisseur d'IA à décider, issue #51). Déterministe : il reformule les chiffres du rapport et classe
// les trois composantes de la plus faible à la plus forte, puis reprend les liens habitudes → score s'il y en a.
// Le rapport l'indique (« Texte de démonstration »).
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Tracking;
using sleeptracker.Services.Habits;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Reports.Ai;

public sealed class DemoAiReportWriter(IStringLocalizer<SharedResource> localizer, ILogger<DemoAiReportWriter> logger) : IAiReportWriter
{
    public bool IsAvailable => true;

    public Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Rapport rédigé par le texte de démonstration (aucun fournisseur d'IA configuré).");

        var sleep = DurationText.Format(localizer, scores.AverageSleepMinutes);
        var target = DurationText.Format(localizer, scores.TargetSleepMinutes);
        var summary = scores.AverageScore is { } average
            ? localizer["Over {0} nights, your average Sleep Score is {1}/100 and you slept {2} per night on average, for a goal of {3}.",
                scores.Nights, average, sleep, target].Value
            : localizer["Over {0} nights, you slept {1} per night on average, for a goal of {2}.",
                scores.Nights, sleep, target].Value;

        // Composante la plus faible d'abord (part de son maximum) ; sans score, l'écart à l'objectif décide de la durée
        var parts = new (string Key, decimal Ratio)[]
        {
            ("duration", scores.AverageDurationScore is { } d ? d / SleepScoreCalculator.MaxDurationPoints : DurationRatio(scores)),
            ("quality", scores.AverageQualityScore is { } q ? q / SleepScoreCalculator.MaxQualityPoints : scores.AverageQuality / 10m),
            ("routine", scores.AverageRoutineScore is { } r ? r / SleepScoreCalculator.MaxRoutinePoints : 1m)
        };
        var items = parts.OrderBy(p => p.Ratio).ThenBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => Item(p.Key, scores, sleep, target))
            .ToList();

        // Liens habitudes → score (#55) : seulement s'il y a un écart net, avec les mêmes phrases que la page
        // Habitudes et le rappel « association »
        if (scores.HabitLinks is { } links
            && links.Habits.Any(h => h.Status is HabitLinkStatus.Higher or HabitLinkStatus.Lower)
            && HabitLinksText.Fallback(localizer, links) is { } habits)
            items.Add(new(localizer["Look at what goes with your nights."], $"{habits} {localizer[HabitLinksText.AssociationNoticeKey]}"));

        return Task.FromResult(new ReportRecommendationsDto(ReportRecommendationsDto.DemoSource, summary, items));
    }

    private static decimal DurationRatio(ReportScoresDto scores) =>
        scores.TargetSleepMinutes <= 0 ? 1m : Math.Min(1m, (decimal)scores.AverageSleepMinutes / scores.TargetSleepMinutes);

    private ReportRecommendationDto Item(string key, ReportScoresDto scores, string sleep, string target) => key switch
    {
        "duration" => new(localizer["Protect your sleep time."],
            localizer["Your actual sleep averages {0} for a goal of {1}. Choose a bedtime that leaves enough time in bed to reach it.", sleep, target]),
        "quality" => new(localizer["Watch your sleep quality."],
            localizer["You rate your nights {0}/10 on average. Log your evening habits to spot what sets your best nights apart.",
                scores.AverageQuality.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture)]),
        _ => new(localizer["Keep regular hours."],
            localizer["Your bedtime varies by ± {0} min and your wake-up time by ± {1} min. Stable hours, even on weekends, help your regularity.",
                scores.BedtimeStdDevMinutes, scores.WakeTimeStdDevMinutes])
    };
}
