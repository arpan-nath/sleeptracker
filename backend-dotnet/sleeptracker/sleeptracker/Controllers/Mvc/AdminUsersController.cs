using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services;
using sleeptracker.Models.ViewModels.Admin;
using sleeptracker.Models;
namespace sleeptracker.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = AdminUserAccess.Policy)]
[Route("Admin/Users")]
public sealed class AdminUsersController(IAdminUserService users, IDataProtectionProvider protection,
    IAdminAccountCreationService creation, SignInManager<AppUser> signIn) : Controller
{
    // Jeton de confirmation (#74) : émis par la page de confirmation, lié à l'admin, au compte et au rôle, valable 15 minutes.
    private ITimeLimitedDataProtector Confirmations => protection.CreateProtector("AdminUsers.ConfirmRole").ToTimeLimitedDataProtector();
    private static readonly TimeSpan ConfirmationLifetime = TimeSpan.FromMinutes(15);
    // Même normalisation que le service (ToUpperInvariant, égalité ordinale) : aucune écriture du nom n'échappe à la confirmation.
    private static string? Privileged(string? role) => role is null ? null :
        AdminUserAccess.PrivilegedRoles.FirstOrDefault(r => string.Equals(r.ToUpperInvariant(), role.ToUpperInvariant(), StringComparison.Ordinal));
    private static string ConfirmationKey(string id, string role, bool assigned) => $"{id}\n{role.ToUpperInvariant()}\n{assigned}";
    private string ConfirmationPayload(string id, string role, bool assigned) => $"{ActorId}\n{ConfirmationKey(id, role, assigned)}\n";
    private string? ConfirmedVersion(string id, string role, bool assigned, string? confirmation)
    {
        if (string.IsNullOrEmpty(confirmation)) return null;
        try
        {
            var payload = Confirmations.Unprotect(confirmation);
            var prefix = ConfirmationPayload(id, role, assigned);
            return payload.StartsWith(prefix, StringComparison.Ordinal) ? payload[prefix.Length..] : null;
        }
        catch (System.Security.Cryptography.CryptographicException) { return null; }
    }
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet("")]
    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken ct = default, string? roleFilter = null, sleeptracker.Enums.AccountStatus? status = null)
    {
        if (!ModelState.IsValid || (status.HasValue && !Enum.IsDefined(status.Value))) return BadRequest();
        return View(await users.SearchAsync(search, page, ct, roleFilter, status));
    }
    [HttpGet("new")]
    public async Task<IActionResult> New(CancellationToken ct)
    {
        var roles=await creation.AllowedRolesAsync(ActorId,ct);
        return roles.Count==0 ? Forbid() : View(new AdminAccountForm {AllowedRoles=roles,Roles=["User"]});
    }
    [HttpPost("new"), ValidateAntiForgeryToken]
    public async Task<IActionResult> New(AdminAccountForm form, CancellationToken ct)
    {
        // Ne jamais prendre les rôles autorisés dans le formulaire.
        form.AllowedRoles=await creation.AllowedRolesAsync(ActorId,ct);
        if(form.AllowedRoles.Count==0 || form.Roles.Any(role => !form.AllowedRoles.Contains(role))) return Forbid();
        if (!form.Roles.Contains("User") && !form.Roles.Contains("Redacteur"))
            foreach (var field in new[] { "DateOfBirth", "Timezone", "TargetSleepHours", "Goal" }) ModelState.Remove(field);
        if(ModelState.IsValid)
        {
            var result=await creation.CreateAsync(ActorId,new(form.Command(),form.Roles),ct);
            if(result.Forbidden) return Forbid();
            if(result.UserId is { } id) return RedirectToAction(nameof(Details),new {id});
            foreach(var error in result.Errors) ModelState.AddModelError(error.Field,error.MessageKey);
        }
        Response.StatusCode=422;
        form.Password=form.ConfirmPassword="";

        return View(form);
    }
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
    /// <summary>Confirme l'attribution d'un rôle privilégié ou la modification de son propre compte.</summary>
    [HttpGet("{id}/role/{role}")]
    public async Task<IActionResult> ConfirmRole(string id, string role, CancellationToken ct, bool assigned = true)
    {
        var detail = await users.GetAsync(ActorId, id, ct);
        if (detail is null) return NotFound();
        var self = id == ActorId;
        var canonical = detail.EditableRoles.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
        if (!ModelState.IsValid || canonical is null || (!self && (!assigned || Privileged(canonical) is null))
            || detail.User.Roles.Contains(canonical) == assigned || (assigned && canonical == "Redacteur"))
            return RedirectToAction(nameof(Details), new { id });
        ViewData["Role"] = canonical;
        ViewData["Assigned"] = assigned;
        ViewData["Self"] = self;
        ViewData["ConfirmationKey"] = ConfirmationKey(id, canonical, assigned);
        ViewData["Confirmation"] = Confirmations.Protect(ConfirmationPayload(id, canonical, assigned) + detail.Version, ConfirmationLifetime);
        return View(detail);
    }
    [HttpPost("{id}/status"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(string id, bool? suspended, CancellationToken ct)
    {
        if (!ModelState.IsValid || suspended is null) return BadRequest();
        return Result(await users.ChangeStatusAsync(ActorId,id,suspended.Value,ct),id);
    }
    [HttpPost("{id}/role"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Role(string id, string? role, bool? assigned, string? confirmation, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(role) || assigned is null) return BadRequest();
        var self = id == ActorId;
        var privileged = Privileged(role);
        if (self && privileged == "SuperAdmin") return Forbid();
        // La confirmation est liée à l'action et à la version du compte.
        if (self || (assigned.Value && privileged is not null))
        {
            var confirmedRole = privileged ?? role;
            if (ConfirmedVersion(id, confirmedRole, assigned.Value, confirmation) is not { } version)
            {
                if (!string.IsNullOrEmpty(confirmation)) TempData["AdminRoleConfirmation"] = ConfirmationKey(id, confirmedRole, assigned.Value);
                return RedirectToAction(nameof(ConfirmRole), new { id, role = confirmedRole, assigned = assigned.Value ? (bool?)null : false });
            }
            var result = await users.ChangeRoleAsync(ActorId, id, confirmedRole, assigned.Value, ct, version);
            if (self && result == AdminUserChangeStatus.Changed
                && await signIn.UserManager.FindByIdAsync(id) is { } account)
                await signIn.RefreshSignInAsync(account);
            return Result(result, id);
        }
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
