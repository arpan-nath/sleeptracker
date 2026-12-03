using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Habits.Ai;

namespace sleeptracker.Services.Reports.Ai;

/// <summary>Rédaction seule via Ollama : aucune donnée de compte, note ou nuit détaillée n'est transmise.</summary>
public sealed class LocalAiReportWriter(HttpClient client, IOptions<LocalAiOptions> options) : IAiReportWriter
{
    private static readonly JsonSerializerOptions StrictJson = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };
    public bool IsAvailable => true; // Configuré ; une panne réseau est traitée lors de la génération, sans débit.

    public Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        return OllamaJsonChat.RunAsync(settings.TimeoutSeconds, cancellationToken, async token =>
        {
            var language = OllamaJsonChat.Language();
            // Projection volontaire : NightList reste uniquement dans le rapport interne et le PDF.
            var aggregates = new
            {
                scores.Start, scores.End, scores.Nights, scores.ScoredNights, scores.AverageScore,
                scores.AverageDurationScore, scores.AverageQualityScore, scores.AverageRoutineScore,
                scores.AverageSubjectivePoints, scores.AverageEfficiencyPoints, scores.AverageRefreshmentPoints,
                scores.AverageSleepMinutes, scores.TargetSleepMinutes, scores.AverageGapMinutes,
                scores.AverageQuality, scores.BedtimeStdDevMinutes, scores.WakeTimeStdDevMinutes,
                HabitLinks = HabitLinksAggregates(scores)
            };
            var schema = Schema();
            var prompt = $"""
                Tu rédiges un rapport de suivi SleepTrack exclusivement en {language}.
                Les chiffres sont déjà calculés en C# : ne recalcule aucun score et n'invente aucun chiffre,
                aucune tendance temporelle, cause, habitude ou information absente des données.
                Les scores moyens concernent seulement scoredNights. Une valeur null est inconnue, jamais zéro.
                Dictionnaire des données :
                averageScore = Score de Sommeil moyen sur 100 ; averageDurationScore = composante durée sur 40 ;
                averageQualityScore = composante qualité sur 30 ; averageRoutineScore = composante régularité sur 30.
                averageQuality = qualité RESSENTIE moyenne sur 10, indépendante des sous-composantes du score.
                averageSubjectivePoints, averageEfficiencyPoints, averageRefreshmentPoints = sous-composantes
                historiques du score : leur absence ne signifie PAS que la qualité ressentie est absente.
                Ne commente pas les sous-composantes nulles. Ne qualifie pas les scores de bons, mauvais,
                faibles ou élevés : aucun seuil d'interprétation ne t'est fourni. Indique toujours le dénominateur.
                averageSleepMinutes = durée moyenne ; targetSleepMinutes = objectif personnel ;
                averageGapMinutes = moyenne moins objectif. Toutes ces durées sont en minutes.
                Une moyenne ne prouve pas que chaque nuit présente le même écart. Ne parle pas de dette,
                de sommeil réparateur, de privation, ni de profondeur du sommeil : ces faits ne sont pas mesurés.
                bedtimeStdDevMinutes et wakeTimeStdDevMinutes = dispersion des horaires en minutes.
                Zéro indique des horaires stables ; cela ne justifie JAMAIS de les faire varier.
                habitLinks (null s'il n'y a rien à comparer) = liens habitudes → score déjà calculés : habit =
                habitude notée la veille d'une nuit, avec son seuil ; nightsWith / nightsWithout = nuits précédées ou
                non de l'habitude ; averageWith / averageWithout = Score de Sommeil moyen sur 100 de ces nuits ;
                difference = averageWith moins averageWithout, en points ; status = higher (moyenne plus haute avec
                l'habitude), lower (plus basse) ou similar (écart inférieur à similarThreshold, pas de différence nette).
                Si une habitude a le status higher ou lower, le résumé peut citer l'écart le plus grand avec ses deux
                moyennes sur 100, comme une association observée dans les données de l'utilisateur. N'écris JAMAIS
                qu'une habitude cause, provoque, améliore ou dégrade le sommeil. Sans higher ni lower, ne parle
                d'aucune habitude.
                Résume uniquement les observations chiffrées disponibles en 2 à 3 phrases factuelles.
                Propose 1 à 3 conseils parmi ces pistes seulement, reformulés dans la langue demandée :
                - Préserver des horaires de coucher et de lever réguliers.
                - Réserver suffisamment de temps au repos selon l'objectif personnel.
                - Favoriser une chambre calme, sombre et confortable.
                - Seulement si habitLinks contient au status lower la caféine, l'alcool ou les écrans : essayer
                  quelques jours sans cette habitude telle que habit la définit, avec le même seuil (aucune caféine
                  après l'heure indiquée ; aucun verre d'alcool de la journée ; moins de minutes d'écran avant le
                  coucher que le seuil), puis comparer dans SleepTrack, en rappelant qu'il s'agit d'une association,
                  pas d'une cause. Pour l'exercice, le stress et la sieste, aucun conseil : l'écart peut seulement
                  être cité dans le résumé.
                Présente ces conseils comme des pistes générales, sans promettre d'effet ni supposer une habitude
                absente de habitLinks.
                Ne pose aucun diagnostic, ne prescris aucun traitement ni médicament.
                Réponds uniquement avec le JSON demandé, sans Markdown. Garde le résumé sous 1000 caractères,
                les titres sous 100 et chaque conseil sous 450. Schéma : {schema.GetRawText()}
                """;
            var content = await OllamaJsonChat.SendAsync(client, settings, prompt,
                JsonSerializer.Serialize(aggregates, ReportJson.Options), schema, 1800, token);
            var narrative = JsonSerializer.Deserialize<Narrative>(content, StrictJson);
            var result = new ReportRecommendationsDto("ollama:" + settings.Model, narrative?.Summary!, narrative?.Items!);
            if (!result.IsValid()) throw new InvalidOperationException("Contenu IA invalide.");
            return result;
        });
    }

    /// <summary>
    /// Liens habitudes → score comparables seulement, décrits de façon générique (sans dates ni notes) ; null s'il n'y
    /// en a aucun, pour que l'IA ne parle pas d'habitudes.
    /// </summary>
    internal static object? HabitLinksAggregates(ReportScoresDto scores) =>
        scores.HabitLinks is { HasComparisons: true } links
            ? new
            {
                links.MinimumNightsPerSide, links.SimilarThreshold,
                Habits = links.Habits
                    .Where(h => h.Status != HabitLinkStatus.Insufficient)
                    .Select(h => new
                    {
                        Habit = LocalAiHabitLinksWriter.Describe(h), h.NightsWith, h.NightsWithout, h.AverageWith,
                        h.AverageWithout, h.Difference, h.Status
                    })
                    .ToList()
            }
            : null;

    private sealed record Narrative(string Summary, IReadOnlyList<ReportRecommendationDto> Items);

    private static JsonElement Schema() => JsonSerializer.SerializeToElement(new
    {
        type = "object", additionalProperties = false, required = new[] { "summary", "items" },
        properties = new
        {
            summary = new { type = "string", minLength = 1, maxLength = ReportRecommendationsDto.MaxSummaryLength },
            items = new
            {
                type = "array", minItems = 1, maxItems = ReportRecommendationsDto.MaxItems,
                items = new
                {
                    type = "object", additionalProperties = false, required = new[] { "title", "text" },
                    properties = new
                    {
                        title = new { type = "string", minLength = 1, maxLength = ReportRecommendationsDto.MaxTitleLength },
                        text = new { type = "string", minLength = 1, maxLength = ReportRecommendationsDto.MaxTextLength }
                    }
                }
            }
        }
    });
}
