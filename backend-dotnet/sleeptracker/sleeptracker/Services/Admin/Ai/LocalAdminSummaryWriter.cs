using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Reports.Ai;

namespace sleeptracker.Services.Admin.Ai;

public sealed partial class LocalAdminSummaryWriter(HttpClient client, IOptions<LocalAiOptions> options) : IAdminSummaryWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 8 };

    public Task<string> WriteAsync(AdminSummaryInput input, CancellationToken ct)
    {
        var settings = options.Value;
        if (settings.Provider != "Ollama") throw new InvalidOperationException("Synthèse IA non configurée.");
        return OllamaJsonChat.RunAsync(settings.TimeoutSeconds, ct, async token =>
        {
            var schema = JsonSerializer.SerializeToElement(new {
                type="object", additionalProperties=false, required=new[] {"summary"},
                properties=new {summary=new {type="string",minLength=1,maxLength=1200}} });
            var system = $"""
                Tu résumes les statistiques administratives de SleepTrack, exclusivement en {OllamaJsonChat.Language()}.
                Réponds en JSON avec une seule propriété summary : 2 à 5 phrases de texte brut, au maximum 1200 caractères.
                Les données sont calculées par le serveur et limitées aux droits du lecteur. Ne mentionne aucun autre indicateur.
                from/to : période actuelle UTC ; previousFrom/previousTo : période précédente de même durée.
                metrics : current et previous sont les totaux ; difference et percentChange sont déjà calculés.
                Registered accounts compte les comptes inscrits encore présents, Completed reports les PDF terminés,
                Credits sold les crédits achetés (pas un revenu monétaire), Active accounts les comptes distincts actifs,
                Article views les consultations (pas des visiteurs uniques). Ne somme jamais les comptes actifs.
                Une valeur null est indisponible et jamais zéro. Un indicateur dont currentComplete ou previousComplete
                est false est partiel : signale cette limite, ne compare pas ses valeurs et ne calcule aucun écart.
                Si percentChange est null, ne donne aucun pourcentage. N'effectue aucun calcul ni arrondi supplémentaire.
                N'invente aucun chiffre, explication causale, prédiction, conseil commercial ou donnée individuelle.
                N'ajoute ni titre, ni liste, ni HTML, ni Markdown. Ne répète pas les dates dans le texte.
                Les variations sont des observations, pas des preuves de succès ou d'échec.
                """;
            var content = await OllamaJsonChat.SendAsync(client, settings, system,
                JsonSerializer.Serialize(input, JsonOptions), schema, 700, token);
            var summary = JsonSerializer.Deserialize<Narrative>(content, JsonOptions)?.Summary?.Trim();
            if (string.IsNullOrWhiteSpace(summary) || summary.Length > 1200 || summary.Contains('<') || summary.Contains('>')
                || !KnownFigures(summary, input)) throw new InvalidOperationException("Synthèse IA invalide.");
            return summary;
        });
    }

    // Contrôle des chiffres seulement : la véracité sémantique du texte n'est pas garantie par ce garde-fou.
    internal static bool KnownFigures(string summary, AdminSummaryInput input)
    {
        var known = input.Metrics.SelectMany(m => new decimal?[] { m.Current, m.Previous, m.Difference, m.PercentChange })
            .Where(v => v.HasValue).Select(v => Math.Abs(v!.Value)).ToHashSet();
        var dates = new[] { input.From, input.To, input.PreviousFrom, input.PreviousTo }
            .Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToHashSet();
        if (IsoDate().Matches(summary).Any(m => !dates.Contains(m.Value))) return false;
        var withoutDates = IsoDate().Replace(summary, "");
        return Number().Matches(withoutDates).All(m => decimal.TryParse(m.Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var number) && known.Contains(number));
    }
    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex IsoDate();
    [GeneratedRegex(@"\d+(?:[.,]\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex Number();
    private sealed record Narrative(string Summary);
}
