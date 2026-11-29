using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
namespace sleeptracker.Services.Identity;

/// <summary>Refuse les sessions de comptes suspendus, y compris les jetons déjà émis, à la prochaine requête.</summary>
public sealed class ActiveAccountMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ApplicationDbContext db)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (context.User.Identity?.IsAuthenticated == true && id is not null &&
            !await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.Status == AccountStatus.Active, context.RequestAborted))
        {
            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/hubs")) context.Response.StatusCode = 401;
            else await context.ChallengeAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        await next(context);
    }
}
