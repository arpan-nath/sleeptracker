using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
namespace sleeptracker.Services.Identity;

public sealed class ActiveAccountRequirement : IAuthorizationRequirement;
public sealed class ActiveAccountHandler(ApplicationDbContext db) : AuthorizationHandler<ActiveAccountRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ActiveAccountRequirement requirement)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        // Les jetons machine sans utilisateur ne représentent pas un compte à suspendre.
        if (id is null || await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.Status == AccountStatus.Active)) context.Succeed(requirement);
    }
}
