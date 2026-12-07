// Areas/Identity/Pages/Account/ResetPasswordConfirmation.cshtml.cs — mot de passe réinitialisé (issue #64).
// Depuis React, la connexion ramène au chemin React du lien reçu (issue #91).
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Services.Navigation;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ResetPasswordConfirmationModel : PageModel
{
    /// <summary>Chemin React où revenir après la connexion ; null depuis Razor.</summary>
    public string? ReturnUrl { get; private set; }

    public async Task OnGetAsync() => ReturnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext);
}
