using System.Security.Claims;
using sleeptracker.DTOs.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize(Policy = AdminAccess.Policy)]
public sealed class AdminController(IAdminOverviewService overview, AdminStatisticsService statistics) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken, DateOnly? from = null, DateOnly? to = null, StatisticsPeriod period = StatisticsPeriod.Day)
    {
        if (!ModelState.IsValid) return BadRequest();
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var model = string.IsNullOrEmpty(actorId)
            ? await overview.GetAsync(cancellationToken)
            : await overview.GetAsync(actorId, cancellationToken);
        try { model = model with { Statistics = await statistics.GetAsync(from, to, period, cancellationToken) }; }
        catch (ArgumentException) { return BadRequest(); }
        return View(model);
    }
}
