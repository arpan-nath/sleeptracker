using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services;
namespace sleeptracker.Controllers;

[Authorize(Policy = AdminUserAccess.Policy)]
[Route("Admin/Users")]
public sealed class AdminUsersController(IAdminUserService users) : Controller
{
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet("")]
    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken ct = default) => View(await users.SearchAsync(search, page, ct));
    [HttpGet("{id}")]
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        var detail = await users.GetAsync(ActorId, id, ct);
        return detail is null ? NotFound() : View(detail);
    }
    [HttpGet("{id}/suspend")]
    public async Task<IActionResult> Suspend(string id, CancellationToken ct)
    {
        var detail = await users.GetAsync(ActorId, id, ct);
        if (detail is null) return NotFound();
        return detail.CanChangeStatus ? View(detail) : Forbid();
    }
    [HttpPost("{id}/status"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(string id, bool? suspended, CancellationToken ct)
    {
        if (!ModelState.IsValid || suspended is null) return BadRequest();
        return Result(await users.ChangeStatusAsync(ActorId,id,suspended.Value,ct),id);
    }
    [HttpPost("{id}/role"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Role(string id, string? role, bool? assigned, CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(role) || assigned is null) return BadRequest();
        return Result(await users.ChangeRoleAsync(ActorId,id,role,assigned.Value,ct),id);
    }
    private IActionResult Result(AdminUserChangeStatus result, string id)
    {
        if (result == AdminUserChangeStatus.NotFound) return NotFound();
        if (result == AdminUserChangeStatus.Forbidden) return Forbid();
        TempData["AdminUserStatus"] = result switch
        {
            AdminUserChangeStatus.Changed => "User updated. The change has been recorded.",
            AdminUserChangeStatus.Unchanged => "No change was needed.",
            AdminUserChangeStatus.Conflict => "This account changed in the meantime. Check its current state and try again.",
            _ => "This change is not available for this account."
        };
        return RedirectToAction(nameof(Details),new { id });
    }
}
