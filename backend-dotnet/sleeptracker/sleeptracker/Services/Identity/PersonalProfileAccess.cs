using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Identity;

internal static class PersonalProfileAccess
{
    public static string ProfileUrl(HttpContext context) => context.Request.PathBase +
        (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/hubs")
            || context.Request.Path.StartsWithSegments("/app")
            ? ApiAuth.ReactBasePath + "profile" : "/Identity/Account/Manage");

    public static Task<bool> IsIncompleteAsync(HttpContext context, ApplicationDbContext db)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        return id is null ? Task.FromResult(false) : db.Users.AsNoTracking().AnyAsync(u => u.Id == id &&
            (u.DateOfBirth == null || u.TargetSleepHours == null
                || string.IsNullOrWhiteSpace(u.Timezone) || string.IsNullOrWhiteSpace(u.Goal)), context.RequestAborted);
    }
}

/// <summary>Vérifie le profil après la validation des jetons de l'API et du hub.</summary>
public sealed class ApiPersonalProfileMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ApplicationDbContext db)
    {
        var path = context.Request.Path;
        if (context.User.Identity?.IsAuthenticated == true && context.GetEndpoint() is not null
            && !path.Equals(new PathString("/api/account/access"), StringComparison.OrdinalIgnoreCase)
            && !path.Equals(new PathString("/api/account/profile"), StringComparison.OrdinalIgnoreCase)
            // L'administration ne demande pas le profil personnel, comme /Admin (AdminSpaceMiddleware)
            && !path.StartsWithSegments("/api/admin", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWithSegments(sleeptracker.Hubs.SupportHub.Path, StringComparison.OrdinalIgnoreCase)
            && await PersonalProfileAccess.IsIncompleteAsync(context, db))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { code = "profile_incomplete", profileUrl = PersonalProfileAccess.ProfileUrl(context) }, context.RequestAborted);
            return;
        }
        await next(context);
    }
}
