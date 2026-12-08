// Services/Reports/Ai/DemoAiReportWriter.cs — texte de démonstration, sans IA, en développement et dans les tests
// seulement (fournisseur d'IA à décider, issue #51). Déterministe : il reformule les chiffres du rapport et classe
// les trois composantes de la plus faible à la plus forte.
// Le rapport l'indique (« Texte de démonstration »).
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Tracking;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Reports.Ai;

public sealed class DemoAiReportWriter(IStringLocalizer<SharedResource> localizer, ILogger<DemoAiReportWriter> logger) : IAiReportWriter
{
    public bool IsAvailable => true;

    public Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Rapport rédigé par le texte de démonstration (aucun fournisseur d'IA configuré).");
        return Task.FromResult(Write(localizer, scores));
    }

    /// <summary>
    /// Texte de démonstration dans la langue de CurrentUICulture. Aussi utilisé à la lecture pour afficher un rapport
    /// de démonstration dans la langue courante (issue #104).
    /// </summary>
    public static ReportRecommendationsDto Write(IStringLocalizer localizer, ReportScoresDto scores)
    {
        var sleep = DurationText.Format(localizer, scores.AverageSleepMinutes);
        var target = DurationText.Format(localizer, scores.TargetSleepMinutes);

        // Composante la plus faible d'abord (part de son maximum) ; sans score, l'écart à l'objectif décide de la durée
        var parts = new (string Key, decimal Ratio)[]
        {
            ("duration", scores.AverageDurationScore is { } d ? d / SleepScoreCalculator.MaxDurationPoints : DurationRatio(scores)),
            ("quality", scores.AverageQualityScore is { } q ? q / SleepScoreCalculator.MaxQualityPoints : scores.AverageQuality / 10m),
            ("routine", scores.AverageRoutineScore is { } r ? r / SleepScoreCalculator.MaxRoutinePoints : 1m)
        };
        var items = parts.OrderBy(p => p.Ratio).ThenBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => Item(localizer, p.Key, scores, sleep, target))
            .ToList();

        return new ReportRecommendationsDto(ReportRecommendationsDto.DemoSource, Summary(localizer, scores), items);
    }

    /// <summary>
    /// Résumé factuel (nuits, score moyen, durée moyenne et objectif), sans jugement ni diagnostic. Sert aussi de résumé
    /// à un rapport IA lu dans une autre langue que celle de sa génération (issue #104).
    /// </summary>
    public static string Summary(IStringLocalizer localizer, ReportScoresDto scores)
    {
        var sleep = DurationText.Format(localizer, scores.AverageSleepMinutes);
        var target = DurationText.Format(localizer, scores.TargetSleepMinutes);
        return scores.AverageScore is { } average
            ? localizer["Over {0} nights, your average Sleep Score is {1}/100 and you slept {2} per night on average, for a goal of {3}.",
                scores.Nights, average, sleep, target].Value
            : localizer["Over {0} nights, you slept {1} per night on average, for a goal of {2}.",
                scores.Nights, sleep, target].Value;
    }

    private static decimal DurationRatio(ReportScoresDto scores) =>
        scores.TargetSleepMinutes <= 0 ? 1m : Math.Min(1m, (decimal)scores.AverageSleepMinutes / scores.TargetSleepMinutes);

    private static ReportRecommendationDto Item(IStringLocalizer localizer, string key, ReportScoresDto scores, string sleep, string target) => key switch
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
