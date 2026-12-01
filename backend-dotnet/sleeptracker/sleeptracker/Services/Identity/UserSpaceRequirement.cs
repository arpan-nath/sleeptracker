using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Identity;

/// <summary>Seuls les comptes ayant un rôle usager accèdent à l'espace personnel.</summary>
public sealed class UserSpaceRequirement : IAuthorizationRequirement;

public sealed class UserSpaceHandler(ApplicationDbContext db) : AuthorizationHandler<UserSpaceRequirement>
{
    /// <summary>Raison d'échec posée seulement pour un rôle administratif confirmé (voir UserSpaceDeniedResultHandler).</summary>
    public const string AdminSpaceReason = "admin-space";

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, UserSpaceRequirement requirement)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        // Jeton sans utilisateur (ex. client machine) : échec ordinaire, sans signal d'espace administratif.
        if (context.User.Identity?.IsAuthenticated != true || id is null) return;
        // Les jetons déjà émis peuvent ne pas contenir les rôles actuels : vérifier aussi la base.
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                           where ur.UserId == id select r.Name!).ToListAsync();
        if (roles.Contains("User") || roles.Contains("Redacteur")) context.Succeed(requirement);
        else if (roles.Any(AdminAccess.Roles.Contains)) context.Fail(new AuthorizationFailureReason(this, AdminSpaceReason));
    }
}
