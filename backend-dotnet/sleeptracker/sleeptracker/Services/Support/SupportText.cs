using System.Globalization;
using sleeptracker.Enums;

namespace sleeptracker.Services.Support;

/// <summary>Clés de traduction et dates des pages d'assistance (#109), communes aux vues utilisateur et support.</summary>
public static class SupportText
{
    public static string Topic(SupportTopic topic) => topic switch
    {
        SupportTopic.Reports => "Reports",
        SupportTopic.Credits => "Credits",
        SupportTopic.Account => "Account",
        _ => "Other"
    };

    /// <summary>Statut vu par l'utilisateur (« en attente de votre réponse ») ou par le support (« de l'utilisateur »).</summary>
    public static string Status(SupportRequestStatus status, bool staff) => status switch
    {
        SupportRequestStatus.Open => "Open",
        SupportRequestStatus.AwaitingUser => staff ? "Awaiting user" : "Awaiting your reply",
        _ => "Resolved"
    };

    /// <summary>Pastille : ouverte = action attendue (marque), en attente = information (données), résolue = contour.</summary>
    public static string Chip(SupportRequestStatus status) => status switch
    {
        SupportRequestStatus.Open => "st-chip--pending",
        SupportRequestStatus.AwaitingUser => "st-chip--ok",
        _ => "st-chip--outline"
    };

    /// <summary>Date et heure dans le fuseau de l'utilisateur (UTC s'il est inconnu), dans la langue de l'interface.</summary>
    public static string Local(DateTime utc, string? timezone)
    {
        var zone = TimeZoneInfo.Utc;
        if (!string.IsNullOrWhiteSpace(timezone) && TimeZoneInfo.TryFindSystemTimeZoneById(timezone, out var found)) zone = found;
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        return local.ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);
    }

    /// <summary>Date en UTC pour l'administration (comme les autres listes du support), suivie de « UTC » dans la vue.</summary>
    public static string Utc(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);

    public static string Iso(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    public static string ReportRange(DateOnly start, DateOnly end) =>
        $"{start.ToString("d MMM yyyy", CultureInfo.CurrentCulture)} – {end.ToString("d MMM yyyy", CultureInfo.CurrentCulture)}";
}
