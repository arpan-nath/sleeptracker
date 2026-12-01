// Controllers/Mvc/ExperimentsController.cs — expériences personnelles (évolution #56) : lancer et arrêter une
// expérience depuis le tableau de bord. POST + antiforgery, puis retour à la carte du tableau de bord (PRG).
// Aucun calcul ici : tout passe par IExperimentService.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;
using sleeptracker.Services.Experiments;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
[Route("Experiments")]
public class ExperimentsController(IExperimentService experiments, IUserClock userClock) : Controller
{
    /// <summary>Message de la carte après une action (clé de localisation), lu par ExperimentsViewComponent.</summary>
    public const string StatusKey = "ExperimentsStatus";

    /// <summary>Ancre de la carte dans le tableau de bord.</summary>
    public const string Anchor = "st-exp";

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de gérer ses expériences.");

    [HttpPost("Start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(string? key, int period = DashboardPeriods.Default)
    {
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        TempData[StatusKey] = await experiments.StartAsync(UserId, key, today, HttpContext.RequestAborted) switch
        {
            ExperimentStartResult.Started => "Experiment started. Your first night counts from tonight.",
            ExperimentStartResult.AlreadyRunning => "An experiment is already in progress. Stop it before starting another one.",
            _ => "This experiment does not exist."
        };
        return BackToCard(period);
    }

    /// <summary>Arrête l'expérience affichée sur la carte (clé et date de lancement envoyées par le formulaire).</summary>
    [HttpPost("Stop")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Stop(string? key, DateOnly startDate, int period = DashboardPeriods.Default)
    {
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        TempData[StatusKey] = await experiments.StopAsync(UserId, key, startDate, today, HttpContext.RequestAborted)
            ? "Experiment stopped. The comparison covers the nights before the stop."
            : "This experiment is no longer in progress.";
        return BackToCard(period);
    }

    // Retour à la carte, sur la période affichée avant l'action (7, 30 ou 90 jours)
    private RedirectResult BackToCard(int period)
    {
        period = DashboardPeriods.Normalize(period);
        var dashboard = period == DashboardPeriods.Default
            ? Url.Action("Index", "Dashboard")
            : Url.Action("Index", "Dashboard", new { period });
        return Redirect($"{dashboard}#{Anchor}");
    }
}
