// Services/Reports/Ai/ReportAdvice.cs — catalogue des conseils que l'IA peut choisir (par identifiant) : libellé dans
// la culture courante, et reconnaissance des conseils d'un rapport déjà rédigé, pour les traduire dans une autre
// langue (issue #104).
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Reports;

namespace sleeptracker.Services.Reports.Ai;

public static class ReportAdvice
{
    public const string RegularHours = "regular-hours";
    public const string SleepTime = "sleep-time";
    public const string Bedroom = "bedroom";

    public static readonly IReadOnlyList<string> Keys = [RegularHours, SleepTime, Bedroom];

    /// <summary>Conseil dans la langue de CurrentUICulture.</summary>
    public static ReportRecommendationDto Localize(IStringLocalizer localizer, string key) => key switch
    {
        RegularHours => new(localizer["Keep regular hours."],
            localizer["Aim for consistent bedtimes and wake-up times."]),
        SleepTime => new(localizer["Protect your sleep time."],
            localizer["Leave enough time in bed to meet your sleep goal."]),
        Bedroom => new(localizer["Make your bedroom comfortable."],
            localizer["Keep your bedroom quiet, dark and comfortable."]),
        _ => throw new InvalidOperationException("Conseil de rapport inconnu.")
    };

    /// <summary>
    /// Identifiants des conseils si chacun (titre ET texte) est un conseil du catalogue dans une même langue
    /// (fr, en ou es) ; sinon null (texte libre, conseils de démonstration, ancien libellé…).
    /// </summary>
    public static (string Language, IReadOnlyList<string> Keys)? Recognize(IStringLocalizer localizer, IReadOnlyList<ReportRecommendationDto>? items)
    {
        if (items is not { Count: > 0 }) return null;
        foreach (var language in ReportCulture.Languages)
        {
            Dictionary<string, ReportRecommendationDto> catalog;
            using (ReportCulture.Use(language))
                catalog = Keys.ToDictionary(key => key, key => Localize(localizer, key));

            var keys = new List<string>(items.Count);
            foreach (var item in items)
            {
                var match = catalog.FirstOrDefault(advice => item is not null
                    && advice.Value.Title == item.Title && advice.Value.Text == item.Text).Key;
                if (match is null) break;
                keys.Add(match);
            }
            if (keys.Count == items.Count) return (language, keys);
        }
        return null;
    }
}
