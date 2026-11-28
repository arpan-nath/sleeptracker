using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize(Policy = AdminAccess.Policy)]
public sealed class AdminController(IAdminOverviewService overview) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await overview.GetAsync(cancellationToken));
}
