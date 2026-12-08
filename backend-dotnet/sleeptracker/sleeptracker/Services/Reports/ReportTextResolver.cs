// Services/Reports/ReportTextResolver.cs — texte d'un rapport terminé dans la langue courante (issue #104), à partir
// de Report.RecommendationsJson et des chiffres enregistrés (Report.ScoresJson) : aucun appel à l'IA, aucun débit.
// 1. Texte obtenu à la génération pour cette langue ; 2. sinon, texte de démonstration régénéré depuis les chiffres ;
// 3. sinon, texte d'origine s'il est déjà dans cette langue (ou si sa langue est inconnue) ; 4. sinon (IA, autre
// langue) : conseils traduits d'après leurs identifiants et résumé factuel reconstitué depuis les chiffres, signalé
// par SummaryFromScores.
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Reports.Ai;

namespace sleeptracker.Services.Reports;

public static class ReportTextResolver
{
    public static ReportRecommendationsDto Resolve(IStringLocalizer localizer, StoredReportText stored, ReportScoresDto scores)
    {
        var current = ReportCulture.Current;
        if (stored.Translations is { } translations && translations.TryGetValue(current, out var translation) && translation is not null)
            return new ReportRecommendationsDto(stored.Source, translation.Summary, translation.Items);

        if (stored.Source == ReportRecommendationsDto.DemoSource)
            return DemoAiReportWriter.Write(localizer, scores);

        var original = new ReportRecommendationsDto(stored.Source, stored.Summary, stored.Items);
        var advice = ReportAdvice.Recognize(localizer, stored.Items);
        var language = stored.Language ?? advice?.Language;
        if (language is null || language == current) return original;

        var items = advice is { } known
            ? known.Keys.Select(key => ReportAdvice.Localize(localizer, key)).ToList()
            : stored.Items;
        return new ReportRecommendationsDto(stored.Source, DemoAiReportWriter.Summary(localizer, scores), items)
        {
            SummaryFromScores = true
        };
    }

    /// <summary>Format enregistré : texte de la langue de la demande et textes obtenus par langue (langue de la demande comprise).</summary>
    public static StoredReportText Store(ReportRecommendationsDto original, string language,
        IReadOnlyDictionary<string, StoredReportTranslation> translations) => new()
    {
        Source = original.Source,
        Summary = original.Summary,
        Items = original.Items,
        Language = language,
        Translations = translations
    };
}
