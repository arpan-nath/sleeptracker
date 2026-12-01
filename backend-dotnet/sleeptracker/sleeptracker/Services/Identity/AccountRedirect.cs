// Services/Identity/AccountRedirect.cs — page d'arrivée après l'inscription ou la connexion.
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace sleeptracker.Services.Identity;

public static class AccountRedirect
{
    /// <summary>Accueil administratif ou tableau de bord usager selon les rôles.</summary>
    public static string Home(IUrlHelper url, ClaimsPrincipal? user = null) =>
        url.Action("Index", user is not null && AdminAccess.IsAllowed(user) ? "Admin" : "Dashboard") ?? url.Content("~/");

    /// <summary>Les admins arrivent dans leur espace ; les usagers conservent leur retour local (notamment OIDC).</summary>
    public static string LocalOrHome(IUrlHelper url, string? returnUrl, ClaimsPrincipal? user = null) =>
        user is not null && AdminAccess.IsAllowed(user) && !AdminAccess.HasUserSpace(user) ? Home(url, user) :
        !string.IsNullOrEmpty(returnUrl) && url.IsLocalUrl(returnUrl) ? returnUrl : Home(url);
}
