using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Identity;

/// <summary>
/// Un des rôles donnés, relu en base à chaque requête : les jetons d'accès du client React ne portent pas les rôles, et un
/// rôle retiré doit couper l'accès sans attendre l'expiration du jeton (issue #86).
/// </summary>
public sealed class AdminRoleRequirement(IReadOnlyList<string> roles) : IAuthorizationRequirement
{
    public IReadOnlyList<string> Roles { get; } = roles;
}

public sealed class AdminRoleHandler(ApplicationDbContext db) : AuthorizationHandler<AdminRoleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRoleRequirement requirement)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (context.User.Identity?.IsAuthenticated != true || id is null) return;
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                           where ur.UserId == id select r.Name!).ToListAsync();
        if (roles.Any(requirement.Roles.Contains)) context.Succeed(requirement);
    }
}
