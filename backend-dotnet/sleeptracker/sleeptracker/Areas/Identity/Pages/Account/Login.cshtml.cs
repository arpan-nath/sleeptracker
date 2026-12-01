using sleeptracker.Data;
using sleeptracker.Services;
// Areas/Identity/Pages/Account/Login.cshtml.cs — connexion (cahier des charges 4.A).
// Verrouillage après 5 échecs (options dans Program.cs) ; compte suspendu ou désactivé refusé avec le message générique.
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LoginModel(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    IOptions<IdentityOptions> identityOptions,
    ILogger<LoginModel> logger, ApplicationDbContext db) : PageModel
{
    /// <summary>Même message pour un courriel inconnu, un mauvais mot de passe ou un compte suspendu.</summary>
    public const string GenericError = "Incorrect email address or password.";

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; private set; }

    public string? FormError { get; private set; }

    /// <summary>Durée du verrouillage, pour le message (5 minutes).</summary>
    public int LockoutMinutes => (int)identityOptions.Value.Lockout.DefaultLockoutTimeSpan.TotalMinutes;

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(string? returnUrl = null)
    {
        if (signInManager.IsSignedIn(User))
            return LocalRedirect(AccountRedirect.LocalOrHome(Url, returnUrl, User));

        // Repart d'un état propre si une connexion externe était en cours
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        ReturnUrl = returnUrl;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        Input.Email = Input.Email?.Trim() ?? string.Empty;

        if (!ModelState.IsValid)
            return Page();

        var user = await userManager.FindByEmailAsync(Input.Email);
        if (user is null || user.Status != AccountStatus.Active)
        {
            // Ni le courriel inconnu ni le statut du compte ne sont révélés
            FormError = GenericError;
            return Page();
        }

        var result = await signInManager.PasswordSignInAsync(user, Input.Password, Input.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            user.LastLoginAt = DateTime.UtcNow;
            AuditTrail.Add(db, user.Id, AuditAction.Login, AuditCategory.Authentication);
            await userManager.UpdateAsync(user);
            logger.LogInformation("Connexion réussie.");
            return LocalRedirect(AccountRedirect.LocalOrHome(Url, returnUrl, await signInManager.CreateUserPrincipalAsync(user)));
        }

        if (result.RequiresTwoFactor)
            return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, Input.RememberMe });

        if (result.IsLockedOut)
        {
            logger.LogWarning("Compte verrouillé après trop d'échecs de connexion.");
            FormError = "Too many failed attempts. Your account is locked for {0} minutes.";
            return Page();
        }

        FormError = GenericError;
        return Page();
    }
}
