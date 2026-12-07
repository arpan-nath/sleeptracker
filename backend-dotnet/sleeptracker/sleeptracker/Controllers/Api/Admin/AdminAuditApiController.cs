// Journal React : même recherche et périmètre que le journal Razor.
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Admin;
using sleeptracker.DTOs.Common;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api.Admin;

[Authorize(Policy = ApiAuth.AdminAuditPolicy)]
[Route("api/admin/audit")]
public sealed class AdminAuditApiController(IAdminAuditService audit, UserManager<AppUser> users,
    IStringLocalizer<SharedResource> localizer) : AdminApiControllerBase(localizer)
{
    private static readonly string[] Importance = ["routine", "change", "sensitive", "deletion"];

    [HttpGet("options")]
    public async Task<IActionResult> Options()
    {
        var actor = await users.FindByIdAsync(UserId);
        if (actor is null) return ForbiddenProblem();
        var roles = await users.GetRolesAsync(actor);
        var all = AdminAuditAccess.CanViewAllCategories(roles.ToArray());
        return Ok(new {
            CanViewAllCategories = all,
            Roles = new[] { "User", "Redacteur" }.Concat(AdminAccess.Roles),
            Categories = (all ? Enum.GetValues<AuditCategory>() : []).Select(c => new { Value = c.ToString(), Label = Localizer[AdminAuditFormatter.CategoryKey(c)].Value }),
            Actions = Enum.GetValues<AuditAction>().Select(a => new { Value = a.ToString(), Label = Localizer[AdminAuditFormatter.ActionKey(a)].Value }),
            EventTypes = Importance.Select(i => new { Value = i, Label = Localizer["AuditImportance." + i].Value })
        });
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, AuditCategory? category = null,
        [FromQuery(Name = "action")] AuditAction? auditAction = null, string? search = null,
        int page = 1, string? from = null, string? to = null, string? roleFilter = null, string? importance = null)
    {
        importance = string.IsNullOrWhiteSpace(importance) ? null : importance.Trim();
        if ((importance is not null && !Importance.Contains(importance)) ||
            (category.HasValue && !Enum.IsDefined(category.Value)) ||
            (auditAction.HasValue && !Enum.IsDefined(auditAction.Value))) return BadRequest();
        var errors = new List<FieldError>();
        DateOnly? Date(string? value, string field, string message)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
            errors.Add(new(field, "invalid", message));
            return null;
        }
        var start = Date(from, "from", "Enter a valid start date.");
        var end = Date(to, "to", "Enter a valid end date.");
        if (start.HasValue && end.HasValue && start > end)
            errors.Add(new("to", "range", "The end date must be on or after the start date."));
        if (errors.Count > 0) return UnprocessableProblem("Check the highlighted fields before continuing.", errors);
        var result = await audit.SearchAsync(UserId, new AdminAuditQuery(category, auditAction, search, page, start, end, roleFilter, importance), ct);
        return Ok(new {
            Entries = result.Entries.Select(e => AdminAuditEntryView.From(e, Localizer)),
            result.CanViewAllCategories, result.Search, result.Page, result.PageCount, result.Total
        });
    }
}
