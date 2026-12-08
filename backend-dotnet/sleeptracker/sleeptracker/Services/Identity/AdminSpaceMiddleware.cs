using sleeptracker.Data;

namespace sleeptracker.Services.Identity;

/// <summary>Sépare la navigation des comptes administratifs sans élargir leurs permissions spécialisées.</summary>
public sealed class AdminSpaceMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ApplicationDbContext db)
    {
        if (AdminAccess.IsAllowed(context.User) && !AdminAccess.HasUserSpace(context.User) && IsUserPage(context))
        {
            // Chaque interface garde son administration : /app → administration React, sinon /Admin (Razor)
            if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                context.Response.Redirect(context.Request.PathBase
                    + (context.Request.Path.StartsWithSegments("/app") ? "/app/admin" : "/Admin"));
            else context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        var page = context.Request.RouteValues["page"]?.ToString();
        var profileOrSecurity = page?.StartsWith("/Account/Manage/", StringComparison.OrdinalIgnoreCase) == true;
        if (AdminAccess.HasUserSpace(context.User) && !profileOrSecurity && IsUserPage(context)
            && await PersonalProfileAccess.IsIncompleteAsync(context, db))
        {
            if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                context.Response.Redirect(PersonalProfileAccess.ProfileUrl(context));
            else context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next(context);
    }

    private static bool IsUserPage(HttpContext context)
    {
        var controller = context.Request.RouteValues["controller"]?.ToString();
        var action = context.Request.RouteValues["action"]?.ToString();
        var page = context.Request.RouteValues["page"]?.ToString();
        if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/hubs")) return false;
        // Retour de connexion OIDC du client React : protocole, pas une page. Le rediriger (admin vers /app/admin,
        // profil incomplet vers le profil) ferait perdre le code avant que le client le lise : boucle de connexion.
        if (context.Request.Path.StartsWithSegments("/app/callback")) return false;
        // Administration du client React (issue #86) : ni espace usager ni profil personnel, comme /Admin
        if (context.Request.Path.StartsWithSegments("/app/admin")) return false;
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
