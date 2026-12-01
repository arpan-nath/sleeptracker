using sleeptracker.Enums;
using sleeptracker.Data;
using sleeptracker.Services;
// Areas/Identity/Pages/Account/LoginWith2fa.cshtml.cs — 2e étape de la connexion : code de l'application
// d'authentification (issue #50). Remplace la page Identity par défaut (stylée et traduite).
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LoginWith2faModel(SignInManager<AppUser> signIn, UserManager<AppUser> users, ILogger<LoginWith2faModel> logger, ApplicationDbContext db) : PageModel
{
    [BindProperty]
    public string? Code { get; set; }

    [BindProperty]
    public bool RememberMachine { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool RememberMe { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? FormError { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        // Seulement après un mot de passe correct (cookie temporaire de 2e étape)
        return await signIn.GetTwoFactorAuthenticationUserAsync() is null ? RedirectToPage("./Login") : Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null || user.Status != sleeptracker.Enums.AccountStatus.Active) return RedirectToPage("./Login");

        var code = (Code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
        if (code.Length != 6 || !code.All(char.IsAsciiDigit))
            return Invalid("Enter the 6-digit code shown in your app.");

        var result = await signIn.TwoFactorAuthenticatorSignInAsync(code, RememberMe, RememberMachine);
        if (result.Succeeded)
        {
            user.LastLoginAt = DateTime.UtcNow;
            AuditTrail.Add(db, user.Id, AuditAction.Login, AuditCategory.Authentication);
            await users.UpdateAsync(user);
            logger.LogInformation("Connexion réussie avec la double authentification.");
            return LocalRedirect(AccountRedirect.LocalOrHome(Url, ReturnUrl, await signIn.CreateUserPrincipalAsync(user)));
        }
        if (result.IsLockedOut)
        {
            logger.LogWarning("Compte verrouillé après trop de codes invalides.");
            return Invalid("Too many failed attempts. Your account is locked for {0} minutes.");
        }
        return Invalid("This code is not valid. Check the time on your phone and try the new code.");
    }

    private PageResult Invalid(string message)
    {
        FormError = message;
        Code = null;
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return Page();
    }
}
