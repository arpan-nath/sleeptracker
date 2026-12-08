using Duende.IdentityServer.Services;
using Microsoft.Extensions.Options;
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
        var react = IsReactPath(returnUrl);
        if (!react && returnUrl.StartsWith("/connect/", StringComparison.OrdinalIgnoreCase))
            react = (await interaction.GetAuthorizationContextAsync(returnUrl, context.RequestAborted))?.Client.ClientId == ApiAuth.ReactClientId;
        var logoutId = context.Request.Query["logoutId"].ToString();
        if (!react && !string.IsNullOrEmpty(logoutId))
            react = (await interaction.GetLogoutContextAsync(logoutId, context.RequestAborted))?.ClientId == ApiAuth.ReactClientId;
        // Accès direct via une origine dédiée React (ex. proxy Vite) sans ReturnUrl : évite les liens Razor 404.
        if (!react && string.IsNullOrEmpty(returnUrl) && string.IsNullOrEmpty(logoutId))
        {
            var settings = context.RequestServices.GetService<IOptions<IdentityServerSettings>>()?.Value;
            var requestOrigin = $"{context.Request.Scheme}://{context.Request.Host}";
            react = settings?.MatchReactOrigin(requestOrigin) is not null;
        }
        context.Items[typeof(IdentityNavigation)] = react;
        return react;
    }

    /// <summary>
    /// Chemin React où revenir après une page Identity ouverte depuis React (ex. le lien d'un courriel) ; null depuis Razor.
    /// Seul un chemin local sous /app est repris : un retour OIDC (/connect/…), qui expire, devient l'accueil React.
    /// </summary>
    public static async Task<string?> ReactReturnUrlAsync(HttpContext context)
    {
        if (!await IsReactAsync(context)) return null;
        var returnUrl = context.Request.Query["ReturnUrl"].ToString();
        if (string.IsNullOrEmpty(returnUrl) && context.Request.HasFormContentType)
            returnUrl = (await context.Request.ReadFormAsync(context.RequestAborted))["ReturnUrl"].ToString();
        if (!IsReactPath(returnUrl)) return "/app/";
        // Le client est servi sous /app/ : /app seul n'existe pas (404 avec Vite)
        return returnUrl.Split('?', '#')[0] == "/app" ? "/app/" + returnUrl[4..] : returnUrl;
    }

    private static bool IsReactPath(string returnUrl)
    {
        var path = returnUrl.Split('?', '#')[0];
        if (path != "/app" && !path.StartsWith("/app/", StringComparison.OrdinalIgnoreCase)) return false;
        // Le navigateur résout « . », « .. » (même encodés) et « \ » : /app/../Reports mènerait à /Reports.
        var decoded = Uri.UnescapeDataString(path);
        return !decoded.Contains('\\') && decoded.Split('/').All(segment => segment is not ("." or ".."));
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
        "/Identity/Account/Manage/ChangePassword" => "/app/account/password",
        "/Identity/Account/Manage/PersonalData" => "/app/account/data",
        "/Identity/Account/Manage/Support" => "/app/account/support",
        _ => path
    };
}
