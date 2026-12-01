using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services;
using sleeptracker.Models.ViewModels.Admin;
namespace sleeptracker.Controllers;

[Authorize(Policy = AdminUserAccess.Policy)]
[Route("Admin/Users")]
public sealed class AdminUsersController(IAdminUserService users, IDataProtectionProvider protection, IAdminAccountCreationService creation) : Controller
{
    // Jeton de confirmation (#74) : émis par la page de confirmation, lié à l'admin, au compte et au rôle, valable 15 minutes.
    private ITimeLimitedDataProtector Confirmations => protection.CreateProtector("AdminUsers.ConfirmRole").ToTimeLimitedDataProtector();
    private static readonly TimeSpan ConfirmationLifetime = TimeSpan.FromMinutes(15);
    // Même normalisation que le service (ToUpperInvariant, égalité ordinale) : aucune écriture du nom n'échappe à la confirmation.
    private static string? Privileged(string? role) => role is null ? null :
        AdminUserAccess.PrivilegedRoles.FirstOrDefault(r => string.Equals(r.ToUpperInvariant(), role.ToUpperInvariant(), StringComparison.Ordinal));
    private string ConfirmationPayload(string id, string role, string version) => $"{ActorId}\n{id}\n{role}\n{version}";
    /// <summary>Version du compte confirmée par le jeton, ou null si le jeton est absent, expiré ou émis pour autre chose.</summary>
    private string? ConfirmedVersion(string id, string role, string? confirmation)
    {
        if (string.IsNullOrEmpty(confirmation)) return null;
        try
        {
            var parts = Confirmations.Unprotect(confirmation).Split('\n');
            return parts.Length == 4 && parts[0] == ActorId && parts[1] == id && parts[2] == role ? parts[3] : null;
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
        if(form.AllowedRoles.Count==0) return Forbid();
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
    /// <summary>Confirmation avant d'attribuer un rôle privilégié (#74) ; sinon retour à la fiche.</summary>
    [HttpGet("{id}/role/{role}")]
    public async Task<IActionResult> ConfirmRole(string id, string role, CancellationToken ct)
    {
        var detail = await users.GetAsync(ActorId, id, ct);
        if (detail is null) return NotFound();
        var privileged = Privileged(role);
        if (privileged is null || !detail.EditableRoles.Contains(privileged) || detail.User.Roles.Contains(privileged))
            return RedirectToAction(nameof(Details), new { id });
        ViewData["Role"] = privileged;
        ViewData["Confirmation"] = Confirmations.Protect(ConfirmationPayload(detail.User.Id, privileged, detail.Version), ConfirmationLifetime);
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
        // Un rôle privilégié ne s'attribue qu'avec le jeton émis par sa page de confirmation (#74), quelle que soit la casse envoyée.
        if (assigned.Value && Privileged(role) is { } privileged)
        {
            // Version du compte vue à la confirmation, revérifiée par le service dans sa transaction
            if (ConfirmedVersion(id, privileged, confirmation) is not { } version)
            {
                // Jeton fourni mais refusé (expiré, autre compte ou autre rôle) : l'expliquer sur la nouvelle confirmation
                if (!string.IsNullOrEmpty(confirmation)) TempData["AdminRoleConfirmation"] = $"{id}\n{privileged}";
                return RedirectToAction(nameof(ConfirmRole), new { id, role = privileged });
            }
            return Result(await users.ChangeRoleAsync(ActorId, id, privileged, true, ct, version), id);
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
