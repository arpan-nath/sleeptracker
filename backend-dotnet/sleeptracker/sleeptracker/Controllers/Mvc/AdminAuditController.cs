using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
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
        CancellationToken ct = default, DateOnly? from = null, DateOnly? to = null, string? roleFilter = null, string? importance = null)
    {
        importance = string.IsNullOrWhiteSpace(importance) ? null : importance.Trim();
        if (importance is not null && importance is not ("routine" or "change" or "sensitive" or "deletion")) return BadRequest();
        SetDateError(nameof(from), "Enter a valid start date.");
        SetDateError(nameof(to), "Enter a valid end date.");
        if (from.HasValue && to.HasValue && from > to)
            ModelState.AddModelError(nameof(to), "The end date must be on or after the start date.");
        if (!ModelState.IsValid)
        {
            if (ModelState.GetFieldValidationState(nameof(from)) != ModelValidationState.Invalid
                && ModelState.GetFieldValidationState(nameof(to)) != ModelValidationState.Invalid)
                return BadRequest();
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return View(new AdminAuditPageDto([], AdminAuditAccess.CanViewAllCategories(User), category, auditAction,
                search ?? "", 1, 1, 0, from, to, roleFilter, importance));
        }
        return View(await audit.SearchAsync(ActorId, new AdminAuditQuery(category, auditAction, search, page, from, to, roleFilter, importance), ct));
    }

    private void SetDateError(string field, string message)
    {
        if (ModelState.GetFieldValidationState(field) != ModelValidationState.Invalid) return;
        ModelState.Remove(field);
        ModelState.AddModelError(field, message);
    }
}
