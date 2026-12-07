// Services/Reports/ReportGenerator.cs — génération d'un rapport en arrière-plan (tâche « report-pdf »).
// 1. Chiffres calculés par l'app (ReportScoresBuilder, et HabitScoreLinks pour les liens habitudes → score) ; 2. texte rédigé par IAiReportWriter à partir de ces chiffres ;
// 3. PDF ; 4. dans une même transaction : rapport terminé et débit de 1 crédit.
// Le texte est rédigé dans la langue de la demande, puis dans les deux autres langues (issue #104) : un échec dans
// ces langues supplémentaires est seulement journalisé, la page reconstitue alors le texte à la lecture.
// Au moindre échec (IA, réponse invalide, PDF, solde), le rapport en cours est retiré : aucun crédit n'est débité,
// l'erreur est journalisée avec l'identifiant du rapport et l'utilisateur est prévenu.
using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Models.ViewModels.Tracking;
using sleeptracker.Services.Habits;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Services.Reports.Pdf;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Reports;

public interface IReportGenerator
{
    /// <param name="culture">Langue de la demande (fr, en, es) : texte et PDF dans cette langue.</param>
    Task GenerateAsync(int reportId, string culture, CancellationToken cancellationToken = default);
}

public sealed class ReportGenerator(
    ApplicationDbContext db,
    IAiReportWriter writer,
    IReportPdfRenderer renderer,
    IReportStorage storage,
    IReportNotifier notifier,
    IOptions<ScoringOptions> scoring,
    IStringLocalizer<SharedResource> localizer,
    TimeProvider time,
    ILogger<ReportGenerator> logger) : IReportGenerator
{
    public async Task GenerateAsync(int reportId, string culture, CancellationToken cancellationToken = default)
    {
        var report = await db.Reports.AsNoTracking()
            .Where(r => r.Id == reportId && r.PdfPath == null)
            .Select(r => new { r.UserId, r.DateRangeStart, r.DateRangeEnd, r.CreatedAt, r.User.TargetSleepHours, r.User.Timezone })
            .SingleOrDefaultAsync(cancellationToken);
        if (report is null)
        {
            logger.LogWarning("Rapport {ReportId} introuvable ou déjà terminé : génération ignorée.", reportId);
            return;
        }

        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        string? fileName = null;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);

            var zone = ReportTime.Zone(report.Timezone);
            var scores = await ScoresAsync(report.UserId, report.DateRangeStart, report.DateRangeEnd,
                (int)Math.Round((report.TargetSleepHours ?? throw new InvalidOperationException("Profil personnel incomplet.")) * 60), zone, cancellationToken);
            var recommendations = await writer.WriteAsync(scores, cancellationToken);
            if (!recommendations.IsValid())
                throw new InvalidOperationException("Réponse du rédacteur IA invalide (texte vide ou trop long).");
            var text = await TranslateAsync(reportId, scores, recommendations, cancellationToken);

            var created = ReportTime.ToLocal(report.CreatedAt, zone);
            var pdf = renderer.Render(PdfModel(scores, recommendations, created));
            fileName = await storage.SaveAsync(reportId, pdf, cancellationToken);

            if (!await CompleteAsync(reportId, report.UserId, scores, text, fileName, cancellationToken))
                throw new InvalidOperationException("Solde insuffisant ou rapport retiré avant la fin de la génération.");
            logger.LogInformation("Rapport {ReportId} généré : 1 crédit utilisé.", reportId);
            await NotifyAsync(report.UserId, reportId, ready: true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Échec de la génération du rapport {ReportId} : aucun crédit n'a été utilisé.", reportId);
            await DiscardAsync(reportId, fileName);
            await NotifyAsync(report.UserId, reportId, ready: false);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    private async Task<ReportScoresDto> ScoresAsync(string userId, DateOnly start, DateOnly end, int targetMinutes, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        var nights = await db.SleepEntries.AsNoTracking()
            .Where(e => e.UserId == userId && e.Date >= start && e.Date <= end)
            .Select(e => new ReportScoresBuilder.NightInput(e.Date, e.Bedtime, e.WakeTime, e.SleepOnsetMinutes, e.Awakenings, e.QualityRating,
                db.SleepScores.Where(s => s.UserId == userId && s.Date == e.Date)
                    .Select(s => new ReportScoresBuilder.ScoreInput(s.TotalScore, s.DurationScore, s.QualityScore, s.RoutineScore, s.ComponentsJson))
                    .FirstOrDefault()) { RecordedTimeZoneId = e.RecordedTimeZoneId })
            .ToListAsync(cancellationToken);
        if (nights.Count == 0)
            throw new InvalidOperationException("Plus aucune nuit dans la plage du rapport.");
        var scores = ReportScoresBuilder.Build(start, end, nights, targetMinutes, scoring.Value.Routine.DayStartHour);
        var recorded = nights.ToDictionary(night => night.Date);
        // Liens habitudes → score sur les nuits de la plage (#55) : même calcul que la page Habitudes, avec les scores
        // déjà lus pour ce rapport (une seule lecture : la section ne peut pas contredire le reste du rapport)
        var scoredNights = nights.Where(n => n.Score is not null).ToDictionary(n => n.Date, n => n.Score!.TotalScore);
        var habitPairs = HabitScoreLinks.Pair(
            await HabitLinksService.LoadHabitDaysAsync(db, userId, start, end, cancellationToken), scoredNights);
        // Inclut la veille du début pour la première nuit. La moyenne reste celle des jours de la plage.
        var firstHabitDate = start == DateOnly.MinValue ? start : HabitNight.HabitDayBefore(start);
        var habitScores = await HabitDayScores.ForUser(db, userId)
            .Where(h => h.Date >= firstHabitDate && h.Date <= end)
            .ToDictionaryAsync(h => h.Date, h => h.Score, cancellationToken);
        var periodHabitScores = habitScores.Where(h => h.Key >= start).Select(h => h.Value).ToList();
        return scores with
        {
            Version = ReportScoresDto.NightlyHabitScoresVersion,
            HabitScore = new ReportHabitScoreDto(periodHabitScores.Count,
                periodHabitScores.Count == 0 ? null : decimal.Round(periodHabitScores.Average(score => (decimal)score), 1, MidpointRounding.AwayFromZero)),
            HabitLinks = HabitScoreLinks.Compute(habitPairs, scoring.Value.Habits, start, end),
            NightList = scores.NightList.Select(night =>
            {
                var input = recorded[night.Date];
                var display = EntryTime.DisplayNight(input.Date, input.Bedtime, input.WakeTime, input.RecordedTimeZoneId, zone);
                var bedtimeDate = DateOnly.FromDateTime(display.Bedtime.DateTime);
                var wakeDate = DateOnly.FromDateTime(display.WakeTime.DateTime);
                return night with
                {
                    Bedtime = TimeOnly.FromDateTime(display.Bedtime.DateTime),
                    WakeTime = TimeOnly.FromDateTime(display.WakeTime.DateTime),
                    DisplayBedtimeDate = bedtimeDate != EntryTime.BedtimeDate(input.Date, input.Bedtime, input.WakeTime)
                        ? bedtimeDate : null,
                    DisplayWakeDate = wakeDate != input.Date ? wakeDate : null,
                    PreviousHabitScore = night.Date != DateOnly.MinValue
                        && habitScores.TryGetValue(HabitNight.HabitDayBefore(night.Date), out var habitScore)
                        ? habitScore : null
                };
            }).ToList()
        };
    }

    /// <summary>
    /// Texte enregistré : celui de la langue de la demande (culture courante), plus celui des deux autres langues.
    /// Pour l'IA, chaque langue reprend les conseils choisis dans la langue de la demande (mêmes identifiants), avec
    /// le résumé rédigé dans cette langue. Un échec ou une réponse invalide n'écarte que la langue concernée.
    /// </summary>
    private async Task<StoredReportText> TranslateAsync(int reportId, ReportScoresDto scores,
        ReportRecommendationsDto recommendations, CancellationToken cancellationToken)
    {
        var language = ReportCulture.Current;
        var translations = new Dictionary<string, StoredReportTranslation>(StringComparer.Ordinal)
        {
            [language] = new(recommendations.Summary, recommendations.Items)
        };
        var adviceKeys = recommendations.Source == ReportRecommendationsDto.DemoSource
            ? null
            : ReportAdvice.Recognize(localizer, recommendations.Items)?.Keys;

        foreach (var other in ReportCulture.Languages.Where(l => l != language))
        {
            try
            {
                using (ReportCulture.Use(other))
                {
                    var written = await writer.WriteAsync(scores, cancellationToken);
                    var items = adviceKeys is null
                        ? written.Items
                        : adviceKeys.Select(key => ReportAdvice.Localize(localizer, key)).ToList();
                    var translated = new ReportRecommendationsDto(recommendations.Source, written.Summary, items);
                    if (!translated.IsValid())
                    {
                        logger.LogWarning("Rapport {ReportId} : texte invalide en {Language}, langue reconstituée à la lecture.", reportId, other);
                        continue;
                    }
                    translations[other] = new(translated.Summary, translated.Items);
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Sans le message : il pourrait reprendre la réponse du fournisseur
                logger.LogWarning("Rapport {ReportId} : texte non rédigé en {Language} ({Error}), langue reconstituée à la lecture.",
                    reportId, other, ex.GetType().Name);
            }
        }
        return ReportTextResolver.Store(recommendations, language, translations);
    }

    private async Task<bool> CompleteAsync(int reportId, string userId, ReportScoresDto scores,
        StoredReportText text, string fileName, CancellationToken cancellationToken)
    {
        var scoresJson = JsonSerializer.Serialize(scores, ReportJson.Options);
        var recommendationsJson = JsonSerializer.Serialize(text, ReportJson.Options);
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // Sérialisable, comme le webhook Stripe : le solde de départ ne peut pas changer avant le débit
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            try
            {
                var balance = await CreditBalance.OfAsync(db, userId, cancellationToken);
                if (balance < 1) return false;
                var updated = await db.Reports.Where(r => r.Id == reportId && r.UserId == userId && r.PdfPath == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(r => r.ScoresJson, scoresJson)
                        .SetProperty(r => r.RecommendationsJson, recommendationsJson)
                        .SetProperty(r => r.PdfPath, fileName), cancellationToken);
                if (updated == 0) return false;

                db.CreditTransactions.Add(new CreditTransaction
                {
                    UserId = userId, Type = CreditTransactionType.Spend, Amount = -1, Balance = balance - 1,
                    ReferenceId = string.Create(CultureInfo.InvariantCulture, $"report:{reportId}"),
                    CreatedAt = time.GetUtcNow().UtcDateTime
                });
                AuditTrail.Add(db, userId, AuditAction.GenerateReport, AuditCategory.Report,
                    new { ReportId = reportId }, time.GetUtcNow().UtcDateTime);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return true;
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        });
    }

    private async Task DiscardAsync(int reportId, string? fileName)
    {
        try
        {
            if (fileName is not null) storage.Delete(fileName);
            await db.Reports.Where(r => r.Id == reportId && r.PdfPath == null).ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Rapport {ReportId} en échec non retiré : il sera retiré au prochain démarrage.", reportId);
        }
    }

    private async Task NotifyAsync(string userId, int reportId, bool ready)
    {
        try
        {
            await notifier.ReportUpdatedAsync(userId, reportId, ready, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // La page affiche l'état au prochain chargement
            logger.LogWarning(ex, "Notification du rapport {ReportId} non envoyée.", reportId);
        }
    }

    private static string PdfClock(TimeOnly time, DateOnly? date) =>
        date is { } changedDate
            ? changedDate.ToString("d MMM", CultureInfo.CurrentCulture) + " · " + time.ToString("t", CultureInfo.CurrentCulture)
            : time.ToString("HH:mm", CultureInfo.InvariantCulture);

    // Mêmes textes que la section « Vos habitudes et votre score » de la page du rapport
    private ReportPdfHabits? HabitsPdf(ReportScoresDto scores)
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

    private ReportPdfModel PdfModel(ReportScoresDto scores, ReportRecommendationsDto recommendations, DateTime created)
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
                PdfClock(n.Bedtime, n.DisplayBedtimeDate),
                PdfClock(n.WakeTime, n.DisplayWakeDate),
                Duration(n.SleepMinutes),
                localizer["{0}/{1}", n.QualityRating, 10],
                n.Score is { } score ? $"{score}/100" : "—",
                n.PreviousHabitScore is { } habitScore ? $"{habitScore}/100" : "—"
            ]).ToList(),
            Habits = HabitsPdf(scores),
            AdviceTitle = localizer["Summary and recommendations"],
            AdviceSource = ReportText.Source(localizer, recommendations.Source),
            Summary = recommendations.Summary,
            Advice = recommendations.Items.Select(i => new ReportPdfAdvice(i.Title, i.Text)).ToList(),
            Disclaimer = ReportText.Disclaimer(localizer, recommendations.Source),
            Footer = localizer["SleepTrack sleep report"]
        };
    }
}
