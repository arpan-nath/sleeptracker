// ViewComponents/ExperimentsViewComponent.cs — carte « Expériences personnelles » du tableau de bord (évolution #56).
// Composant à part pour ne pas alourdir DashboardController ni DashboardDto : il lit IExperimentService à la date du
// jour de l'utilisateur et le message laissé par ExperimentsController après une action.
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Controllers;
using sleeptracker.DTOs.Experiments;
using sleeptracker.Services;
using sleeptracker.Services.Experiments;

namespace sleeptracker.ViewComponents;

public sealed class ExperimentsViewComponent(IExperimentService experiments, IUserClock userClock) : ViewComponent
{
    /// <param name="onlyIfStarted">
    /// Tableau de bord vide (aucune nuit) : la carte n'apparaît que si une expérience existe, pour pouvoir l'arrêter.
    /// </param>
    public async Task<IViewComponentResult> InvokeAsync(bool onlyIfStarted = false)
    {
        var userId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
            ? id
            : throw new InvalidOperationException(
                "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses expériences.");

        var today = await userClock.GetTodayAsync(userId, HttpContext.RequestAborted);
        var data = await experiments.GetAsync(userId, today, HttpContext.RequestAborted);
        if (onlyIfStarted && data.Current is null)
            return Content(string.Empty);

        // Période du tableau de bord (?period=30), renvoyée par les formulaires pour la garder après l'action
        var period = DashboardPeriods.Normalize(int.TryParse(Request.Query["period"], out var p) ? p : DashboardPeriods.Default);
        return View(new ExperimentsCardModel(data, TempData[ExperimentsController.StatusKey] as string, period));
    }
}

/// <param name="Status">Clé de localisation du message après « Commencer » ou « Arrêter », ou null.</param>
/// <param name="Period">Période affichée du tableau de bord (7, 30 ou 90 jours).</param>
public sealed record ExperimentsCardModel(ExperimentsDto Data, string? Status, int Period);
