using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize(Policy = AdminAuditAccess.Policy)]
[Route("Admin/Audit")]
public sealed class AdminAuditController(IAdminAuditService audit) : Controller
{
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("")]
    public async Task<IActionResult> Index(
        AuditCategory? category,
        [FromQuery(Name = "action")] AuditAction? auditAction,
        string? search,
        int page = 1,
        CancellationToken ct = default, DateOnly? from = null, DateOnly? to = null, string? roleFilter = null)
    {
        if (!ModelState.IsValid || (from.HasValue && to.HasValue && from > to)) return BadRequest();
        return View(await audit.SearchAsync(ActorId, new AdminAuditQuery(category, auditAction, search, page, from, to, roleFilter), ct));
    }
}
