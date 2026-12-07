using Duende.IdentityServer.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Services.Navigation;

/// <summary>Navigation des pages Identity partagées : conserve l'interface d'origine sans élargir le proxy Vite.</summary>
public static class IdentityNavigation
{
    public static async Task<bool> IsReactAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/Identity")) return false;
        if (context.Items.TryGetValue(typeof(IdentityNavigation), out var cached)) return cached is true;
        var returnUrl = context.Request.Query["ReturnUrl"].ToString();
        // Les formulaires Identity conservent aussi le retour dans un champ caché (réaffichage après validation).
        if (string.IsNullOrEmpty(returnUrl) && context.Request.HasFormContentType)
            returnUrl = (await context.Request.ReadFormAsync(context.RequestAborted))["ReturnUrl"].ToString();
        var interaction = context.RequestServices.GetRequiredService<IIdentityServerInteractionService>();
        // Seuls des chemins locaux React ou un contexte OIDC validé déterminent l'interface.
        var react = returnUrl == "/app" || returnUrl.StartsWith("/app/", StringComparison.OrdinalIgnoreCase);
        if (!react && returnUrl.StartsWith("/connect/", StringComparison.OrdinalIgnoreCase))
            react = (await interaction.GetAuthorizationContextAsync(returnUrl, context.RequestAborted))?.Client.ClientId == ApiAuth.ReactClientId;
        var logoutId = context.Request.Query["logoutId"].ToString();
        if (!react && !string.IsNullOrEmpty(logoutId))
            react = (await interaction.GetLogoutContextAsync(logoutId, context.RequestAborted))?.ClientId == ApiAuth.ReactClientId;
        context.Items[typeof(IdentityNavigation)] = react;
        return react;
    }

    public static string Path(string path, bool react) => !react ? path : path switch
    {
        "/" => "/app/home",
        "/Dashboard" => "/app/",
        "/Tracking" => "/app/tracking",
        "/Tracking/Habits" => "/app/habits",
        "/Reports" => "/app/reports",
        "/Articles" => "/app/articles",
        "/Equipment" => "/app/equipment",
        "/Admin" => "/app/admin",
        "/Home/Privacy" => "/app/privacy",
        "/WriterApplications" => "/app/writer-application",
        "/Writer/Articles" => "/app/writer/articles",
        "/Identity/Account/Manage" => "/app/profile",
        _ => path
    };
}
