// Services/Reports/Pdf/ReportPdfBuilder.cs — contenu du PDF d'un rapport (ReportPdfModel), traduit et mis en forme dans
// la culture courante à partir des chiffres enregistrés et du texte déjà résolu pour cette langue.
// Même construction à la génération (ReportGenerator) et à la lecture (ReportPdfSource, issue #104) : le PDF servi dans
// une autre langue ne peut pas différer de celui de la génération autrement que par la langue.
using System.Globalization;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Tracking;
using sleeptracker.Services.Habits;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Reports.Pdf;

public static class ReportPdfBuilder
{
    /// <param name="created">Date de la demande, déjà dans le fuseau du profil (ReportTime.ToLocal).</param>
    public static ReportPdfModel Build(IStringLocalizer localizer, ReportScoresDto scores,
        ReportRecommendationsDto recommendations, DateTime created)
    {
        string Duration(int minutes) => DurationText.Format(localizer, minutes);
        string Points(decimal? value, int max) => value is { } v
            ? localizer["{0}/{1}", v.ToString("0.#", CultureInfo.CurrentCulture), max].Value
            : localizer["Not calculated yet"].Value;
        decimal? Ratio(decimal? value, int max) => value / max;

        var qualityDetail = scores.AverageSubjectivePoints is { } subjective
            ? localizer["Perceived {0}/15 · efficiency {1}/10 · rest {2}/5",
                subjective.ToString("0.#", CultureInfo.CurrentCulture),
                (scores.AverageEfficiencyPoints ?? 0).ToString("0.#", CultureInfo.CurrentCulture),
                (scores.AverageRefreshmentPoints ?? 0).ToString("0.#", CultureInfo.CurrentCulture)].Value
            : null;

        return new ReportPdfModel
        {
            Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            Brand = "SleepTrack",
            Title = ReportText.Range(localizer, scores.Start, scores.End),
            Meta = localizer["Nights analysed: {0} · generated on {1}", scores.Nights,
                ReportText.LongDate(localizer, created)],
            CreatedAt = created,
            Kpis =
            [
                new(localizer["Average score"], scores.AverageScore is { } s ? $"{s}/100" : "—"),
                new(localizer["Average duration"], Duration(scores.AverageSleepMinutes)),
                new(localizer["Average quality"], localizer["{0}/{1}", scores.AverageQuality.ToString("0.#", CultureInfo.CurrentCulture), 10])
            ],
            PartsTitle = localizer["Score breakdown"],
            Parts =
            [
                new(localizer["Duration"], Points(scores.AverageDurationScore, SleepScoreCalculator.MaxDurationPoints),
                    Ratio(scores.AverageDurationScore, SleepScoreCalculator.MaxDurationPoints), null),
                new(localizer["Quality"], Points(scores.AverageQualityScore, SleepScoreCalculator.MaxQualityPoints),
                    Ratio(scores.AverageQualityScore, SleepScoreCalculator.MaxQualityPoints), qualityDetail),
                new(localizer["Routine"], Points(scores.AverageRoutineScore, SleepScoreCalculator.MaxRoutinePoints),
                    Ratio(scores.AverageRoutineScore, SleepScoreCalculator.MaxRoutinePoints), null)
            ],
            PartsNote = localizer["Averages over the period. Actual sleep: time in bed, minus the time to fall asleep and 5 minutes per awakening. Regularity: standard deviation of ± {0} min at bedtime and ± {1} min at wake-up.",
                scores.BedtimeStdDevMinutes, scores.WakeTimeStdDevMinutes],
            NightsTitle = localizer["Night by night"],
            NightHeaders = [localizer["Night"], localizer["Bedtime"], localizer["Wake-up time"], localizer["Actual sleep time"], localizer["Quality"], localizer["Sleep Score"],
                localizer["Previous day's Habit Score"]],
            NightRows = scores.NightList.Select(n => (IReadOnlyList<string>)
            [
                n.Date.ToString("ddd d MMM", CultureInfo.CurrentCulture),
                Clock(n.Bedtime, n.DisplayBedtimeDate),
                Clock(n.WakeTime, n.DisplayWakeDate),
                Duration(n.SleepMinutes),
                localizer["{0}/{1}", n.QualityRating, 10],
                n.Score is { } score ? $"{score}/100" : "—",
                n.PreviousHabitScore is { } habitScore ? $"{habitScore}/100" : "—"
            ]).ToList(),
            Habits = Habits(localizer, scores),
            AdviceTitle = localizer["Summary and recommendations"],
            // Dit aussi quand le résumé a été reconstitué depuis les chiffres (SummaryFromScores) ; la mention
            // médicale reste celle de la source du texte
            AdviceSource = ReportText.Source(localizer, recommendations),
            Summary = recommendations.Summary,
            Advice = recommendations.Items.Select(i => new ReportPdfAdvice(i.Title, i.Text)).ToList(),
            Disclaimer = ReportText.Disclaimer(localizer, recommendations.Source),
            Footer = localizer["SleepTrack sleep report"]
        };
    }

    private static string Clock(TimeOnly time, DateOnly? date) =>
        date is { } changedDate
            ? changedDate.ToString("d MMM", CultureInfo.CurrentCulture) + " · " + time.ToString("t", CultureInfo.CurrentCulture)
            : time.ToString("HH:mm", CultureInfo.InvariantCulture);

    // Mêmes textes que la section « Vos habitudes et votre score » de la page du rapport
    private static ReportPdfHabits? Habits(IStringLocalizer localizer, ReportScoresDto scores)
    {
        if (scores.HabitLinks is not { } links) return null;
        string Nights(int count) => count == 1 ? localizer["{0} night", count] : localizer["{0} nights", count];
        var rows = links.Habits
            .Where(h => h.Status != HabitLinkStatus.Insufficient)
            .Select(h => new ReportPdfHabitRow(
                HabitLinksText.Label(localizer, h),
                h.Status switch
                {
                    HabitLinkStatus.Higher => localizer["{0} points higher", HabitLinksText.Points(h.Difference)].Value,
                    HabitLinkStatus.Lower => localizer["{0} points lower", HabitLinksText.Points(h.Difference)].Value,
                    _ => localizer["No clear difference"].Value
                },
                localizer["With this habit {0}/100 ({1}) · without {2}/100 ({3})",
                    HabitLinksText.Score(h.AverageWith), Nights(h.NightsWith),
                    HabitLinksText.Score(h.AverageWithout), Nights(h.NightsWithout)].Value))
            .ToList();
        return new ReportPdfHabits(
            localizer["Habits and the following night"].Value,
            ReportText.HabitScore(localizer, scores.HabitScore),
            rows,
            rows.Count == 0
                ? localizer["Not enough nights in this period to compare a habit: at least {0} nights with it and {0} without are needed, each preceded by a habits day.",
                    links.MinimumNightsPerSide].Value
                : null,
            $"{localizer["The comparison uses your Sleep Score the following night."]} {localizer[HabitLinksText.AssociationNoticeKey]}",
            ReportText.HabitSuggestion(localizer, links));
    }
}
