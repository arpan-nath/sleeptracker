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
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
            ? id
            : throw new InvalidOperationException(
                "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses expériences.");

        var today = await userClock.GetTodayAsync(userId, HttpContext.RequestAborted);
        return View(new ExperimentsCardModel(
            await experiments.GetAsync(userId, today, HttpContext.RequestAborted),
            TempData[ExperimentsController.StatusKey] as string));
    }
}

/// <param name="Status">Clé de localisation du message après « Commencer » ou « Arrêter », ou null.</param>
public sealed record ExperimentsCardModel(ExperimentsDto Data, string? Status);
