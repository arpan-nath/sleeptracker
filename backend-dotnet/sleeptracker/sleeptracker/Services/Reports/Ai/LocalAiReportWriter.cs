using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Reports;

namespace sleeptracker.Services.Reports.Ai;

/// <summary>Rédaction seule via Ollama : aucune donnée de compte, note ou nuit détaillée n'est transmise.</summary>
public sealed class LocalAiReportWriter(HttpClient client, IOptions<LocalAiOptions> options) : IAiReportWriter
{
    private const int MaxResponseBytes = 64 * 1024;
    private static readonly JsonSerializerOptions StrictJson = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };
    public bool IsAvailable => true; // Configuré ; une panne réseau est traitée lors de la génération, sans débit.

    public async Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        try
        {
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
            {
                "en" => "English", "es" => "español", _ => "français"
            };
            // Projection volontaire : NightList reste uniquement dans le rapport interne et le PDF.
            var aggregates = new
            {
                scores.Start, scores.End, scores.Nights, scores.ScoredNights, scores.AverageScore,
                scores.AverageDurationScore, scores.AverageQualityScore, scores.AverageRoutineScore,
                scores.AverageSubjectivePoints, scores.AverageEfficiencyPoints, scores.AverageRefreshmentPoints,
                scores.AverageSleepMinutes, scores.TargetSleepMinutes, scores.AverageGapMinutes,
                scores.AverageQuality, scores.BedtimeStdDevMinutes, scores.WakeTimeStdDevMinutes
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
                Résume uniquement les observations chiffrées disponibles en 2 à 3 phrases factuelles.
                Propose 1 à 3 conseils parmi ces pistes seulement, reformulés dans la langue demandée :
                - Préserver des horaires de coucher et de lever réguliers.
                - Réserver suffisamment de temps au repos selon l'objectif personnel.
                - Favoriser une chambre calme, sombre et confortable.
                Présente ces conseils comme des pistes générales, sans promettre d'effet ni supposer une habitude.
                Ne pose aucun diagnostic, ne prescris aucun traitement ni médicament.
                Réponds uniquement avec le JSON demandé, sans Markdown. Garde le résumé sous 1000 caractères,
                les titres sous 100 et chaque conseil sous 450. Schéma : {schema.GetRawText()}
                """;
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(settings.BaseUrl), "api/chat"))
            {
                Content = JsonContent.Create(new
                {
                    model = settings.Model, stream = false, think = false, format = schema,
                    options = new { temperature = 0, num_predict = 1800, num_ctx = 4096 },
                    messages = new[]
                    {
                        new { role = "system", content = prompt },
                        new { role = "user", content = JsonSerializer.Serialize(aggregates, ReportJson.Options) }
                    }
                })
            };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"L'API IA a retourné HTTP {(int)response.StatusCode}.");
            // La limite porte aussi sur les réponses sans Content-Length (transfert chunked).
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            var bytes = new byte[4096];
            int count;
            while ((count = await stream.ReadAsync(bytes, timeout.Token)) != 0)
            {
                if (buffer.Length + count > MaxResponseBytes)
                    throw new InvalidOperationException("Réponse IA trop volumineuse.");
                buffer.Write(bytes, 0, count);
            }
            using var envelope = JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
            var root = envelope.RootElement;
            if (!root.TryGetProperty("done", out var done) || done.ValueKind != JsonValueKind.True
                || !root.TryGetProperty("done_reason", out var reason) || reason.GetString() != "stop"
                || !root.TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content)
                || content.ValueKind != JsonValueKind.String)
                throw new InvalidOperationException("Réponse IA incomplète.");
            var narrative = JsonSerializer.Deserialize<Narrative>(content.GetString()!, StrictJson);
            var result = new ReportRecommendationsDto("ollama:" + settings.Model, narrative?.Summary!, narrative?.Items!);
            if (!result.IsValid()) throw new InvalidOperationException("Contenu IA invalide.");
            return result;
        }
        // Aucune exception externe n'est conservée : elle pourrait contenir du texte sensible de la réponse.
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Délai de rédaction IA dépassé.");
        }
        catch (HttpRequestException) { throw new InvalidOperationException("API IA inaccessible."); }
        catch (IOException) { throw new InvalidOperationException("Lecture de la réponse IA interrompue."); }
        catch (JsonException) { throw new InvalidOperationException("Réponse IA JSON invalide."); }
        catch (InvalidOperationException) { throw new InvalidOperationException("La réponse de l'API IA est inexploitable."); }
    }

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
