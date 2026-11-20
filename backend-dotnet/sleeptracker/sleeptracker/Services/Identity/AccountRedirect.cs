// Services/Identity/AccountRedirect.cs — page d'arrivée après l'inscription ou la connexion.
using Microsoft.AspNetCore.Mvc;

namespace sleeptracker.Services.Identity;

public static class AccountRedirect
{
    /// <summary>Suivi du sommeil (/Tracking).</summary>
    // TODO (#19) : revenir vers /Dashboard quand le tableau de bord existera.
    public static string Home(IUrlHelper url) =>
        url.Action("Index", "Tracking") ?? url.Content("~/");

    /// <summary>returnUrl seulement s'il est local (pas de redirection ouverte), sinon <see cref="Home"/>.</summary>
    public static string LocalOrHome(IUrlHelper url, string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && url.IsLocalUrl(returnUrl) ? returnUrl : Home(url);
}
