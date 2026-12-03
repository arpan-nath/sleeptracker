// Services/Habits/Ai/LocalAiHabitLinksWriter.cs — formulation des liens habitudes → score via Ollama (#46, #55).
// Seuls des chiffres agrégés sont transmis : description générique de chaque habitude, nombres de nuits, moyennes et
// écarts. Ni nom, ni courriel, ni notes, ni identifiant, ni dates. La réponse est un JSON { "summary": "…" } validé :
// longueur, et chaque nombre cité doit venir des chiffres transmis (sinon, texte sans IA).
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Reports.Ai;

namespace sleeptracker.Services.Habits.Ai;

public sealed partial class LocalAiHabitLinksWriter(HttpClient client, IOptions<LocalAiOptions> options) : IHabitLinksWriter
{
    public const int MaxSummaryLength = 600;
    private static readonly JsonSerializerOptions StrictJson = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8
    };

    public bool IsAvailable => true; // Configuré ; une panne réseau fait garder le texte sans IA.
    public string Source => HabitLinksNarrativeDto.Ai;

    public Task<string> WriteAsync(HabitLinksDto links, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        return OllamaJsonChat.RunAsync(settings.TimeoutSeconds, cancellationToken, async token =>
        {
            var schema = Schema();
            var prompt = $"""
                Tu formules, exclusivement en {OllamaJsonChat.Language()}, les liens entre les habitudes et le Score de
                Sommeil d'un utilisateur de SleepTrack. Les chiffres sont déjà calculés en C# : ne recalcule rien,
                n'invente aucun chiffre, aucune habitude ni aucune information absente des données.
                Dictionnaire des données :
                habit = habitude notée dans la journée, avec son seuil ; nightsWith / nightsWithout = nombre de nuits
                dont la journée d'habitudes de la veille présente ou non l'habitude ; averageWith / averageWithout = Score de
                Sommeil moyen sur 100 de ces nuits ; difference = averageWith moins averageWithout, en points ;
                status = higher (score moyen plus haut avec l'habitude), lower (plus bas) ou similar (écart inférieur
                à similarThreshold points, pas de différence nette).
                Écris 1 à 3 phrases factuelles qui citent les écarts les plus grands, avec les deux moyennes sur 100.
                Ce sont des associations observées dans les données de l'utilisateur : n'écris JAMAIS qu'une habitude
                cause, provoque, améliore ou dégrade le sommeil. Ne pose aucun diagnostic, ne prescris rien, ne donne
                aucun conseil médical et ne qualifie pas les scores de bons ou de mauvais.
                Réponds uniquement avec le JSON demandé, sans Markdown, en moins de 500 caractères.
                Schéma : {schema.GetRawText()}
                """;
            var aggregates = new
            {
                links.WindowDays, links.PairedNights, links.MinimumNightsPerSide, links.SimilarThreshold,
                Habits = links.Habits
                    .Where(h => h.Status != HabitLinkStatus.Insufficient)
                    .Select(h => new
                    {
                        Habit = Describe(h), h.NightsWith, h.NightsWithout, h.AverageWith, h.AverageWithout,
                        h.Difference, h.Status
                    })
            };
            var content = await OllamaJsonChat.SendAsync(client, settings, prompt,
                JsonSerializer.Serialize(aggregates, ReportJson.Options), schema, 600, token);
            var summary = JsonSerializer.Deserialize<Narrative>(content, StrictJson)?.Summary?.Trim();
            if (string.IsNullOrWhiteSpace(summary) || summary.Length > MaxSummaryLength || !CitesOnlyKnownFigures(summary, links))
                throw new InvalidOperationException("Contenu IA invalide.");
            return summary;
        });
    }

    /// <summary>Description générique en anglais, indépendante de la langue de l'interface.</summary>
    public static string Describe(HabitLinkDto link) => link.Key switch
    {
        HabitScoreLinks.LateCaffeine => $"caffeine after {link.Threshold}",
        HabitScoreLinks.Alcohol => "alcohol (1 drink or more)",
        HabitScoreLinks.Screens => $"screens {link.Threshold} min or more before bed",
        HabitScoreLinks.Exercise => $"exercise {link.Threshold} min or more",
        HabitScoreLinks.HighStress => $"stress {link.Threshold}/10 or more",
        HabitScoreLinks.LongNap => $"nap over {link.Threshold} min",
        _ => throw new InvalidOperationException($"Habitude inconnue : {link.Key}.")
    };

    /// <summary>
    /// Garde-fou : chaque nombre du texte doit venir des chiffres transmis (moyennes, écarts, nuits, seuils, échelles).
    /// Un chiffre inventé ou arrondi autrement fait garder le texte sans IA. Le sens des phrases n'est pas vérifié.
    /// </summary>
    public static bool CitesOnlyKnownFigures(string summary, HabitLinksDto links)
    {
        var known = new HashSet<decimal> { 100m, 10m, links.WindowDays, links.PairedNights, links.MinimumNightsPerSide, links.SimilarThreshold };
        foreach (var h in links.Habits.Where(h => h.Status != HabitLinkStatus.Insufficient))
        {
            foreach (var value in new[] { h.AverageWith, h.AverageWithout, h.Difference, -h.Difference })
                if (value is { } v) known.Add(v);
            known.Add(h.NightsWith);
            known.Add(h.NightsWithout);
            // Seuil : « 30 », ou « 14:00 » (14, 00, et l'heure en horloge de 12 heures : 2 pour 14:00, 12 pour 00:00)
            var parts = h.Threshold.Split(':');
            var isClock = parts.Length == 2;
            for (var i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var n)) continue;
                known.Add(n);
                if (isClock && i == 0)
                {
                    if (n > 12) known.Add(n - 12);
                    else if (n == 0) known.Add(12);
                }
            }
        }
        return Number().Matches(summary).All(m =>
            decimal.TryParse(m.Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
            && known.Contains(n));
    }

    [GeneratedRegex(@"\d+(?:[.,]\d+)?")]
    private static partial Regex Number();

    private sealed record Narrative(string Summary);

    private static JsonElement Schema() => JsonSerializer.SerializeToElement(new
    {
        type = "object", additionalProperties = false, required = new[] { "summary" },
        properties = new { summary = new { type = "string", minLength = 1, maxLength = MaxSummaryLength } }
    });
}
