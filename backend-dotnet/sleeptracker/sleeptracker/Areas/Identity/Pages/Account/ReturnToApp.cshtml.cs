// Areas/Identity/Pages/Account/ReturnToApp.cshtml.cs — fin de la connexion de l'app mobile (#108) : un bouton qui
// rouvre l'app avec le code de connexion. Voir Services/Identity/NativeAppReturn.cs.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ReturnToAppModel(IWebHostEnvironment environment) : PageModel
{
    public string Link { get; private set; } = string.Empty;

    public IActionResult OnGet(string? target)
    {
        // Seulement l'adresse de retour de l'app mobile : jamais une redirection ouverte vers un autre schéma
        if (!NativeAppReturn.IsAppCallback(target, NativeAppReturn.Registered(HttpContext), environment.IsDevelopment()))
            return NotFound();
        Link = NativeAppReturn.LinkFor(target!, Request.Headers.UserAgent.ToString());
        return Page();
    }
}
