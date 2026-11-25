// Areas/Identity/Pages/Account/Logout.cshtml.cs — déconnexion. Seul le POST (avec jeton antiforgery) déconnecte :
// un simple lien ou une image ne peut pas déconnecter l'utilisateur à son insu.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Models;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LogoutModel(SignInManager<AppUser> signInManager, ILogger<LogoutModel> logger) : PageModel
{
    public bool IsSignedIn => signInManager.IsSignedIn(User);

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        await signInManager.SignOutAsync();
        logger.LogInformation("Déconnexion.");
        return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/"));
    }
}
