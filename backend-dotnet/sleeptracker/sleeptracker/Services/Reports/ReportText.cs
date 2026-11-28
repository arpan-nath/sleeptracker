// Services/Reports/ReportText.cs — libellés communs à la page « Mes rapports » et au PDF, pour qu'ils disent la même chose.
using System.Globalization;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Reports;

namespace sleeptracker.Services.Reports;

public static class ReportText
{
    /// <summary>« Du 10 au 16 octobre 2026 ».</summary>
    public static string Range(IStringLocalizer localizer, DateOnly start, DateOnly end) =>
        localizer["From {0} to {1}", LongDate(localizer, start), LongDate(localizer, end)];

    /// <summary>« 10 octobre 2026 », « 10 de octubre de 2026 » : le format lui-même est traduit.</summary>
    public static string LongDate(IStringLocalizer localizer, DateTime date) =>
        date.ToString(localizer["d MMMM yyyy"].Value, CultureInfo.CurrentCulture);

    public static string LongDate(IStringLocalizer localizer, DateOnly date) =>
        date.ToString(localizer["d MMMM yyyy"].Value, CultureInfo.CurrentCulture);

    /// <summary>Origine du texte : rédigé par l'IA, ou texte de démonstration (aucun fournisseur d'IA configuré).</summary>
    public static string Source(IStringLocalizer localizer, string source) =>
        source == ReportRecommendationsDto.DemoSource
            ? localizer["Demonstration text written from your scores (no AI provider configured)"]
            : localizer["Written by AI from your scores"];

    public static string Disclaimer(IStringLocalizer localizer, string source) =>
        source == ReportRecommendationsDto.DemoSource
            ? localizer["SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack."]
            : localizer["SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack; the AI only summarises it."];
}
