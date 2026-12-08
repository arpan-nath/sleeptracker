// Services/Identity/AccountRedirect.cs — page d'arrivée après l'inscription ou la connexion.
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace sleeptracker.Services.Identity;

public static class AccountRedirect
{
    /// <summary>Accueil administratif ou tableau de bord usager selon les rôles.</summary>
    public static string Home(IUrlHelper url, ClaimsPrincipal? user = null) =>
        url.Action("Index", user is not null && AdminAccess.IsAllowed(user) ? "Admin" : "Dashboard") ?? url.Content("~/");

    /// <summary>Les admins seuls reviennent à leur fiche après un changement de rôle. Les usagers conservent leur retour local.</summary>
    public static string LocalOrHome(IUrlHelper url, string? returnUrl, ClaimsPrincipal? user = null)
    {
        var local = !string.IsNullOrEmpty(returnUrl) && url.IsLocalUrl(returnUrl);
        if (user is not null && AdminAccess.IsAllowed(user) && !AdminAccess.HasUserSpace(user))
        {
            var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (local && id is not null && AdminUserAccess.IsAllowed(user)
                && string.Equals(returnUrl, url.Action("Details", "AdminUsers", new { area = "", id }), StringComparison.OrdinalIgnoreCase))
                return returnUrl!;
            // Connexion lancée par le client React (issue #86) : on termine l'échange OpenID Connect, et React mène
            // l'administrateur à son administration (/app/admin), comme Razor le mène à /Admin
            if (local && (returnUrl!.StartsWith("/connect/", StringComparison.OrdinalIgnoreCase)
                          || returnUrl.Equals(ApiAuth.ReactBasePath + "admin", StringComparison.OrdinalIgnoreCase)
                          || returnUrl.StartsWith(ApiAuth.ReactBasePath + "admin/", StringComparison.OrdinalIgnoreCase)))
                return returnUrl;
            // Autre écran React (accueil, articles, 404…) : l'administrateur reste dans React, à son administration
            if (local && IsReactPath(returnUrl!))
                return ApiAuth.ReactBasePath + "admin";
            return Home(url, user);
        }
        // Page d'accueil publique React : après connexion, un usager arrive sur son tableau de bord (/app/) plutôt que la vitrine
        if (local && IsReactHome(returnUrl!))
            return ApiAuth.ReactBasePath;
        return local ? returnUrl! : Home(url);
    }

    private static bool IsReactPath(string returnUrl) =>
        returnUrl.Equals(ApiAuth.ReactBasePath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
        || returnUrl.StartsWith(ApiAuth.ReactBasePath, StringComparison.OrdinalIgnoreCase);

    private static bool IsReactHome(string returnUrl)
    {
        var path = returnUrl.Split('?', '#')[0].TrimEnd('/');
        return path.Equals(ApiAuth.ReactBasePath + "home", StringComparison.OrdinalIgnoreCase);
    }
}
