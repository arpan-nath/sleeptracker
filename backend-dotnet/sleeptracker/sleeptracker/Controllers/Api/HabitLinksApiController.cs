// Controllers/Api/HabitLinksApiController.cs — liens habitudes → score de l'utilisateur connecté (/api/habit-links,
// évolution #55) pour le client React : mêmes chiffres et même texte que la carte de la page Razor /Tracking/Habits
// (IHabitLinksService). Espace usager seulement (ApiControllerBase : ApiAuth.UserPolicy). Lecture seule, aucun crédit débité.
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Habits;
using sleeptracker.Services;
using sleeptracker.Services.Habits;

namespace sleeptracker.Controllers.Api;

/// <param name="Links">Comparaisons calculées en C#.</param>
/// <param name="Text">Formulation sans IA, dans la langue de la requête ; null sans habitude comparable.</param>
/// <param name="CanFormulate">La formulation par l'IA (ou la démonstration) peut être demandée à <c>narrative</c>.</param>
public sealed record HabitLinksResponse(HabitLinksDto Links, string? Text, bool CanFormulate);

[Route("api/habit-links")]
public sealed class HabitLinksApiController(
    IHabitLinksService links, IUserClock userClock, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    private static readonly string[] Languages = ["fr", "en", "es"];

    /// <summary>Comparaisons des 90 derniers jours et texte sans IA.</summary>
    /// <param name="lang">Langue du client React (fr, en, es) : elle passe avant le cookie de culture de l'app Razor,
    /// pour que le texte suive la langue affichée par le client.</param>
    [HttpGet]
    [ProducesResponseType<HabitLinksResponse>(StatusCodes.Status200OK)]
    public async Task<HabitLinksResponse> Get([FromQuery] string? lang, CancellationToken cancellationToken)
    {
        UseLanguage(lang);
        var today = await userClock.GetTodayAsync(UserId, cancellationToken);
        var result = await links.GetAsync(UserId, today, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return new HabitLinksResponse(result, links.FallbackText(result), links.CanFormulate);
    }

    /// <summary>Formulation par l'IA (repli sans IA en cas d'échec) ; 204 sans habitude comparable.</summary>
    [HttpGet("narrative")]
    [ProducesResponseType<HabitLinksNarrativeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Narrative([FromQuery] string? lang, CancellationToken cancellationToken)
    {
        UseLanguage(lang);
        var today = await userClock.GetTodayAsync(UserId, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return await links.GetNarrativeAsync(UserId, today, cancellationToken) is { } narrative
            ? Ok(narrative)
            : NoContent();
    }

    // Une langue inconnue est ignorée : la culture de la requête (cookie, puis Accept-Language) reste en place.
    private static void UseLanguage(string? lang)
    {
        if (lang is null || !Languages.Contains(lang, StringComparer.Ordinal)) return;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(lang);
    }
}
