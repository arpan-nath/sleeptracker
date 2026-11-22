// Services/Identity/AccountRedirect.cs — page d'arrivée après l'inscription ou la connexion.
using Microsoft.AspNetCore.Mvc;

namespace sleeptracker.Services.Identity;

public static class AccountRedirect
{
    /// <summary>Tableau de bord (/Dashboard).</summary>
    public static string Home(IUrlHelper url) =>
        url.Action("Index", "Dashboard") ?? url.Content("~/");

    /// <summary>returnUrl seulement s'il est local (pas de redirection ouverte), sinon <see cref="Home"/>.</summary>
    public static string LocalOrHome(IUrlHelper url, string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && url.IsLocalUrl(returnUrl) ? returnUrl : Home(url);
}
