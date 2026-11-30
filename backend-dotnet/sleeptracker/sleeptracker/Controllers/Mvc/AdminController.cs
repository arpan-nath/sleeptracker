using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize(Policy = AdminAccess.Policy)]
public sealed class AdminController(IAdminOverviewService overview) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var model = string.IsNullOrEmpty(actorId)
            ? await overview.GetAsync(cancellationToken)
            : await overview.GetAsync(actorId, cancellationToken);
        return View(model);
    }
}
