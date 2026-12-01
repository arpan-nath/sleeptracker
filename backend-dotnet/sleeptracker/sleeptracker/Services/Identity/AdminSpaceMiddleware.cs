using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Identity;

/// <summary>Sépare la navigation des comptes administratifs sans élargir leurs permissions spécialisées.</summary>
public sealed class AdminSpaceMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ApplicationDbContext db)
    {
        if (AdminAccess.IsAllowed(context.User) && !AdminAccess.HasUserSpace(context.User) && IsUserPage(context))
        {
            if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                context.Response.Redirect(context.Request.PathBase + "/Admin");
            else context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        var api = context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/hubs");
        var page = context.Request.RouteValues["page"]?.ToString();
        var profileOrSecurity = page?.StartsWith("/Account/Manage/", StringComparison.OrdinalIgnoreCase) == true;
        if (context.User.Identity?.IsAuthenticated == true && !profileOrSecurity
            && !context.Request.Path.Equals(new PathString("/api/account/access")) && (IsUserPage(context) || api))
        {
            var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
            var incomplete = await db.Users.AsNoTracking().AnyAsync(u => u.Id == id &&
                (u.DateOfBirth == null || u.Timezone == null || u.Timezone == "" || u.TargetSleepHours == null || u.Goal == null || u.Goal == ""), context.RequestAborted);
            if (incomplete)
            {
                var roles = await AdminAuditService.RolesAsync(db, id!, context.RequestAborted);
                if (roles.Any(AdminAccess.Roles.Contains) && !roles.Contains("User") && !roles.Contains("Redacteur")) incomplete = false;
            }
            if (incomplete)
            {
                if (api)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(new { code = "profile_incomplete", profileUrl = context.Request.PathBase + "/Identity/Account/Manage" });
                }
                else if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                    context.Response.Redirect(context.Request.PathBase + "/Identity/Account/Manage");
                else context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
        }
        await next(context);
    }

    private static bool IsUserPage(HttpContext context)
    {
        var controller = context.Request.RouteValues["controller"]?.ToString();
        var action = context.Request.RouteValues["action"]?.ToString();
        var page = context.Request.RouteValues["page"]?.ToString();
        if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/hubs")) return false;
        if (context.Request.Path.StartsWithSegments("/app")) return true;
        if (page is not null)
            return page.Equals("/Account/Register", StringComparison.OrdinalIgnoreCase)
                || page.Equals("/Account/Manage/Index", StringComparison.OrdinalIgnoreCase)
                || page.Equals("/Account/Manage/PersonalData", StringComparison.OrdinalIgnoreCase);
        if (controller is null) return false; // Assets, protocole OIDC, health check.
        if (controller.StartsWith("Admin", StringComparison.OrdinalIgnoreCase) || controller == "Culture") return false;
        if (controller == "Home" && action is "Privacy" or "Error" or "StatusCode") return false;
        if (controller == "Payments" && action == "Webhook") return false;
        return true;
    }
}
