// Services/Identity/AccountRedirect.cs — page d'arrivée après l'inscription ou la connexion.
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace sleeptracker.Services.Identity;

public static class AccountRedirect
{
    /// <summary>
    /// /Dashboard ; tant que le tableau de bord (#19) n'existe pas, le suivi du sommeil.
    /// (Url.Action génère /Dashboard même sans contrôleur : on vérifie les actions réellement enregistrées.)
    /// </summary>
    public static string Home(IUrlHelper url)
    {
        var actions = url.ActionContext.HttpContext.RequestServices
            .GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items;
        var controller = actions.Any(a =>
            a.RouteValues.TryGetValue("controller", out var c) && c == "Dashboard"
            && a.RouteValues.TryGetValue("action", out var x) && x == "Index")
            ? "Dashboard"
            : "Tracking";
        return url.Action("Index", controller) ?? url.Content("~/");
    }

    /// <summary>returnUrl seulement s'il est local (pas de redirection ouverte), sinon <see cref="Home"/>.</summary>
    public static string LocalOrHome(IUrlHelper url, string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && url.IsLocalUrl(returnUrl) ? returnUrl : Home(url);
}
