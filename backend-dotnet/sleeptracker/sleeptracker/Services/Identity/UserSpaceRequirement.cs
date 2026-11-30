using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Identity;

/// <summary>Un rôle administratif exclut toujours l'espace usager, même avec User ou Redacteur.</summary>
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
        var roles = AdminAccess.Roles.ToArray();
        var admin = AdminAccess.IsAllowed(context.User) || await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                           where ur.UserId == id && roles.Contains(r.Name!) select ur).AnyAsync();
        if (admin) context.Fail(new AuthorizationFailureReason(this, AdminSpaceReason));
        else context.Succeed(requirement);
    }
}
