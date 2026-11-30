// Controllers/Mvc/DashboardController.cs — tableau de bord (cahier des charges 4.D). Aucun calcul ici :
// tout vient de IDashboardService. Période de 7, 30 ou 90 jours, en GET (?period=30).
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
public class DashboardController(IDashboardService dashboard, IUserClock userClock) : Controller
{
    public const int DefaultPeriod = DashboardPeriods.Default;
    public static IReadOnlyList<int> Periods => DashboardPeriods.Allowed;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire son tableau de bord.");

    [HttpGet]
    public async Task<IActionResult> Index(int period = DefaultPeriod, CancellationToken cancellationToken = default)
    {
        var today = await userClock.GetTodayAsync(UserId, cancellationToken);
        return View(await dashboard.GetAsync(UserId, period, today, cancellationToken));
    }
}
