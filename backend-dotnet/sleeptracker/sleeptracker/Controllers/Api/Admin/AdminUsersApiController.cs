using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.Areas.Identity.Pages.Account;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api.Admin;

[Authorize(Policy = ApiAuth.AdminUsersPolicy)]
[Route("api/admin/users")]
public sealed class AdminUsersApiController(IAdminUserService users, IAdminAccountCreationService creation,
    IDataProtectionProvider protection, SignInManager<AppUser> signIn, IStringLocalizer<SharedResource> localizer)
    : AdminApiControllerBase(localizer)
{
    private ITimeLimitedDataProtector Confirmations => protection.CreateProtector("AdminUsers.Api.ConfirmRole").ToTimeLimitedDataProtector();
    private sealed record Confirmation(string Actor, string Target, string Role, bool Assigned, string Version);
    public sealed record RoleInput(string Role, bool? Assigned, string? Confirmation = null);
    public sealed record StatusInput(bool? Suspended);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct, string? search = null, int page = 1, string? roleFilter = null, AccountStatus? status = null)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequest();
        var result = await users.SearchAsync(search, page, ct, roleFilter, status);
        return Ok(new { result.Users, result.Search, result.Page, result.PageCount, result.Total,
            Roles = new[] { "User", "Redacteur" }.Concat(AdminAccess.Roles), Statuses = Enum.GetNames<AccountStatus>(),
            CanCreate = (await creation.AllowedRolesAsync(UserId, ct)).Count > 0 });
    }
    [HttpGet("creation")]
    public async Task<IActionResult> Creation(CancellationToken ct)
    {
        var roles = await creation.AllowedRolesAsync(UserId, ct);
        if (roles.Count == 0) return ForbiddenProblem();
        return Ok(new { AllowedRoles = roles, TimeZones = TimeZoneCatalog.All, SleepHours = RegisterModel.SleepHourChoices,
            DefaultTimezone = TimeZoneCatalog.DefaultId, DefaultSleepHours = RegistrationRules.DefaultSleepHours,
            MaxGoalLength = RegistrationRules.MaxGoalLength });
    }
    [HttpPost]
    public async Task<IActionResult> Create(AdminAccountCreationCommand command, CancellationToken ct)
    {
        var result = await creation.CreateAsync(UserId, command, ct);
        if (result.Forbidden) return ForbiddenProblem();
        return result.UserId is { } id ? Ok(new { Id = id })
            : UnprocessableProblem("Your account was not created. Check the fields marked below.", result.Errors);
    }
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var detail = await users.GetAsync(UserId, id, ct);
        if (detail is null) return NotFound();
        return Ok(new { detail.User, detail.CanChangeStatus, detail.EditableRoles, Self = id == UserId,
            PrivilegedRoles = AdminUserAccess.PrivilegedRoles, detail.CreditBalance, detail.RecentCreditTransactions,
            detail.ReportCount, detail.RecentReports,
            RecentAudit = (detail.RecentAuditLogs ?? []).Select(e => AdminAuditEntryView.From(e, Localizer)) });
    }
    [HttpPost("{id}/status")]
    public async Task<IActionResult> Status(string id, StatusInput input, CancellationToken ct) => input.Suspended is null ? BadRequest() : Result(await users.ChangeStatusAsync(UserId, id, input.Suspended.Value, ct));

    // Lecture seule : le jeton n’accorde aucun droit ; les permissions sont relues lors de la mutation.
    [HttpPost("{id}/role-confirmation")]
    public async Task<IActionResult> PrepareRole(string id, RoleInput input, CancellationToken ct)
    {
        if (input.Assigned is null) return BadRequest();
        var detail = await users.GetAsync(UserId, id, ct);
        if (detail is null) return NotFound();
        var role = Canonical(detail, input.Role);
        if (role is null || (role == "Redacteur" && input.Assigned.Value) || detail.User.Roles.Contains(role) == input.Assigned) return ForbiddenProblem();
        if (!NeedsConfirmation(id, role, input.Assigned.Value)) return BadRequest();
        var payload = JsonSerializer.Serialize(new Confirmation(UserId, id, role, input.Assigned.Value, detail.Version));
        return Ok(new { Token = Confirmations.Protect(payload, TimeSpan.FromMinutes(15)), Role = role, input.Assigned, Self = id == UserId, detail.User });
    }
    [HttpPost("{id}/role")]
    public async Task<IActionResult> Role(string id, RoleInput input, CancellationToken ct)
    {
        if (input.Assigned is null) return BadRequest();
        var detail = await users.GetAsync(UserId, id, ct);
        if (detail is null) return NotFound();
        var role = Canonical(detail, input.Role);
        if (role is null || (role == "Redacteur" && input.Assigned.Value)) return ForbiddenProblem();
        string? version = null;
        if (NeedsConfirmation(id, role, input.Assigned.Value))
        {
            try {
                var payload = string.IsNullOrEmpty(input.Confirmation) ? null : JsonSerializer.Deserialize<Confirmation>(Confirmations.Unprotect(input.Confirmation));
                if (payload is null || payload.Actor != UserId || payload.Target != id || payload.Role != role || payload.Assigned != input.Assigned)
                    return ConflictProblem("This confirmation has expired or no longer matches the account. Check the details and confirm again.");
                version = payload.Version;
            }
            catch (Exception e) when (e is CryptographicException or JsonException) {
                return ConflictProblem("This confirmation has expired or no longer matches the account. Check the details and confirm again.");
            }
        }
        var result = await users.ChangeRoleAsync(UserId, id, role, input.Assigned.Value, ct, version);
        if (id == UserId && result == AdminUserChangeStatus.Changed)
        {
            var session = (await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Principal;
            if (session?.FindFirstValue(ClaimTypes.NameIdentifier) == UserId && await signIn.UserManager.FindByIdAsync(UserId) is { } account)
                await signIn.RefreshSignInAsync(account);
            return Ok(new { Message = Localizer["User updated. The change has been recorded."].Value, Reauthenticate = true });
        }
        return Result(result);
    }
    private bool NeedsConfirmation(string id, string role, bool assigned) => id == UserId || (assigned && AdminUserAccess.PrivilegedRoles.Contains(role));
    private static string? Canonical(AdminUserDetailDto detail, string? role) => detail.EditableRoles.FirstOrDefault(r => string.Equals(r.ToUpperInvariant(), role?.ToUpperInvariant(), StringComparison.Ordinal));
    private IActionResult Result(AdminUserChangeStatus result) => result switch {
        AdminUserChangeStatus.NotFound => NotFound(),
        AdminUserChangeStatus.Forbidden => ForbiddenProblem(),
        AdminUserChangeStatus.Conflict => ConflictProblem("This account changed in the meantime. Check its current state and try again."),
        AdminUserChangeStatus.InvalidInput => UnprocessableProblem("This change is not available for this account.", []),
        _ => Ok(new { Message = Localizer[result == AdminUserChangeStatus.Changed ? "User updated. The change has been recorded." : "No change was needed."].Value, Reauthenticate = false })
    };
}
