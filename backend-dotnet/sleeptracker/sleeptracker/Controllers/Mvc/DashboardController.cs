// Controllers/Mvc/DashboardController.cs — tableau de bord (cahier des charges 4.D). Aucun calcul ici :
// tout vient de IDashboardService. Période de 7, 30 ou 90 jours, en GET (?period=30).
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize]
public class DashboardController(IDashboardService dashboard, IUserClock userClock) : Controller
{
    public const int DefaultPeriod = 7;
    public static readonly IReadOnlyList<int> Periods = [7, 30, 90];

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire son tableau de bord.");

    [HttpGet]
    public async Task<IActionResult> Index(int period = DefaultPeriod, CancellationToken cancellationToken = default)
    {
        // Une période inconnue (lien modifié à la main) affiche la période par défaut
        if (!Periods.Contains(period))
            period = DefaultPeriod;

        var today = await userClock.GetTodayAsync(UserId);
        return View(await dashboard.GetAsync(UserId, period, today, cancellationToken));
    }
}
