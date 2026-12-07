// Areas/Identity/Pages/Account/ResetPassword.cshtml.cs — nouveau mot de passe à partir du lien reçu (issue #64).
// Lien absent, illisible, expiré ou déjà utilisé, courriel sans compte actif : un seul message, qui ne révèle pas
// quels comptes existent. Les erreurs de la politique Identity sont déjà traduites (LocalizedIdentityErrorDescriber).
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Navigation;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ResetPasswordModel(UserManager<AppUser> users, ILogger<ResetPasswordModel> logger) : PageModel
{
    public const string InvalidLink = "This link is invalid or has expired. Ask for a new one.";

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>Lien inutilisable : le formulaire est remplacé par une demande de nouveau lien.</summary>
    public string? FormError { get; private set; }

    /// <summary>Lien demandé depuis React : chemin React gardé jusqu'à la connexion ; null depuis Razor.</summary>
    public string? ReturnUrl { get; private set; }

    // Chaînes nullables : pas de [Required] implicite (message anglais), les contrôles sont faits ci-dessous
    public class InputModel
    {
        public string? Code { get; set; }
        public string? Email { get; set; }
        public string? Password { get; set; }
        public string? ConfirmPassword { get; set; }
    }

    public async Task OnGetAsync(string? code = null)
    {
        Input.Code = code;
        ReturnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext);
        if (string.IsNullOrWhiteSpace(code))
        {
            FormError = InvalidLink;
            Response.StatusCode = StatusCodes.Status400BadRequest;
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        ReturnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext);
        Input.Email = Input.Email?.Trim();
        if (DecodeToken(Input.Code) is not { } token)
        {
            FormError = InvalidLink;
            return Invalid();
        }

        if (string.IsNullOrEmpty(Input.Email))
            ModelState.AddModelError("Input.Email", "Enter your email address.");
        else if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(Input.Email))
            ModelState.AddModelError("Input.Email", "Enter a valid email address.");
        if (string.IsNullOrEmpty(Input.Password))
            ModelState.AddModelError("Input.Password", "Choose a password.");
        else if (Input.Password.Length is < RegistrationRules.MinPasswordLength or > RegistrationRules.MaxPasswordLength)
            ModelState.AddModelError("Input.Password", "The password must contain between 8 and 100 characters.");
        if (string.IsNullOrEmpty(Input.ConfirmPassword))
            ModelState.AddModelError("Input.ConfirmPassword", "Confirm your password.");
        else if (Input.ConfirmPassword != Input.Password)
            ModelState.AddModelError("Input.ConfirmPassword", "The two passwords do not match.");
        if (!ModelState.IsValid) return Invalid();

        var user = await users.FindByEmailAsync(Input.Email!);
        if (user is null || user.Status != AccountStatus.Active)
        {
            FormError = InvalidLink;
            return Invalid();
        }

        var result = await users.ResetPasswordAsync(user, token, Input.Password!);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
                FormError = InvalidLink;
            else
                foreach (var error in result.Errors)
                    ModelState.AddModelError("Input.Password", error.Description);
            return Invalid();
        }

        // Le nouveau mot de passe débloque un compte verrouillé après trop d'essais (jeton de sécurité déjà renouvelé)
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        logger.LogInformation("Mot de passe réinitialisé pour l'utilisateur {UserId}.", user.Id);
        return RedirectToPage("./ResetPasswordConfirmation", new { returnUrl = ReturnUrl });
    }

    private static string? DecodeToken(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private PageResult Invalid()
    {
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        // Les mots de passe ne sont jamais réaffichés
        Input.Password = Input.ConfirmPassword = null;
        return Page();
    }
}
