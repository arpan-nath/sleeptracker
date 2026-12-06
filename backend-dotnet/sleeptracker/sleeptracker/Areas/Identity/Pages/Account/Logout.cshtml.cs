using sleeptracker.Enums;
using sleeptracker.Data;
using sleeptracker.Services;
// Areas/Identity/Pages/Account/Logout.cshtml.cs — déconnexion. Seul le POST (avec jeton antiforgery) déconnecte :
// un simple lien ou une image ne peut pas déconnecter l'utilisateur à son insu.
// Déconnexion lancée par le client React (issue #86) : IdentityServer arrive ici avec un logoutId ; après le POST, on
// revient à l'adresse de retour qu'il a validée pour ce client (/app/), sinon à l'accueil Razor comme avant.
using Duende.IdentityServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Models;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LogoutModel(SignInManager<AppUser> signInManager, ILogger<LogoutModel> logger, ApplicationDbContext db,
    IIdentityServerInteractionService interaction) : PageModel
{
    public bool IsSignedIn => signInManager.IsSignedIn(User);

    /// <summary>Déconnexion demandée par un client OpenID Connect (le client React), transmise par IdentityServer.</summary>
    [BindProperty(SupportsGet = true)]
    public string? LogoutId { get; set; }

    /// <summary>Où mènent « Annuler » et « Retour à l'accueil » : l'interface qui a demandé la déconnexion.</summary>
    public string HomeUrl { get; private set; } = "~/";

    public async Task<IActionResult> OnGetAsync()
    {
        if (await ClientReturnUrlAsync() is { } clientUrl)
        {
            // Déjà déconnecté : rien à confirmer, retour direct dans le client
            if (!IsSignedIn) return Redirect(clientUrl);
            HomeUrl = clientUrl;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        // Lu avant la déconnexion : le contexte de déconnexion d'IdentityServer dépend encore de la session
        var clientUrl = await ClientReturnUrlAsync();
        if (User.Identity?.IsAuthenticated == true)
        {
            AuditTrail.Add(db, signInManager.UserManager.GetUserId(User), AuditAction.Logout, AuditCategory.Authentication);
            await db.SaveChangesAsync(HttpContext.RequestAborted);
        }
        await signInManager.SignOutAsync();
        logger.LogInformation("Déconnexion.");
        if (clientUrl is not null) return Redirect(clientUrl);
        return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/"));
    }

    // Adresse de retour validée par IdentityServer pour le client (post_logout_redirect_uri enregistrée), jamais saisie ici
    private async Task<string?> ClientReturnUrlAsync() =>
        string.IsNullOrEmpty(LogoutId) ? null : (await interaction.GetLogoutContextAsync(LogoutId, HttpContext.RequestAborted))?.PostLogoutRedirectUri;
}
