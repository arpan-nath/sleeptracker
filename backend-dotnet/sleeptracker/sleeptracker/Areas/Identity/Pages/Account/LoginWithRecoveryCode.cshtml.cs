using sleeptracker.Enums;
using sleeptracker.Data;
using sleeptracker.Services;
// Areas/Identity/Pages/Account/LoginWithRecoveryCode.cshtml.cs — 2e étape de la connexion avec un code de récupération
// (téléphone perdu, issue #50). Chaque code ne sert qu'une fois.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LoginWithRecoveryCodeModel(SignInManager<AppUser> signIn, UserManager<AppUser> users,
    ILogger<LoginWithRecoveryCodeModel> logger, ApplicationDbContext db) : PageModel
{
    [BindProperty]
    public string? RecoveryCode { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? FormError { get; private set; }

    public async Task<IActionResult> OnGetAsync() =>
        await signIn.GetTwoFactorAuthenticationUserAsync() is null ? RedirectToPage("./Login") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null || user.Status != sleeptracker.Enums.AccountStatus.Active) return RedirectToPage("./Login");

        var code = (RecoveryCode ?? string.Empty).Replace(" ", string.Empty);
        if (code.Length == 0) return Invalid("Enter one of your recovery codes.");

        var result = await signIn.TwoFactorRecoveryCodeSignInAsync(code);
        if (result.Succeeded)
        {
            user.LastLoginAt = DateTime.UtcNow;
            AuditTrail.Add(db, user.Id, AuditAction.Login, AuditCategory.Authentication);
            await users.UpdateAsync(user);
            logger.LogInformation("Connexion avec un code de récupération.");
            return LocalRedirect(AccountRedirect.LocalOrHome(Url, ReturnUrl, await signIn.CreateUserPrincipalAsync(user)));
        }
        if (result.IsLockedOut)
        {
            logger.LogWarning("Compte verrouillé après trop de codes invalides.");
            return Invalid("Too many failed attempts. Your account is locked for {0} minutes.");
        }
        return Invalid("This recovery code is not valid or was already used.");
    }

    private PageResult Invalid(string message)
    {
        FormError = message;
        RecoveryCode = null;
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return Page();
    }
}
