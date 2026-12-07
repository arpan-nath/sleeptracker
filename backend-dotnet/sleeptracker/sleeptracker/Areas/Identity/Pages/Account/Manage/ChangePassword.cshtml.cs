// Areas/Identity/Pages/Account/Manage/ChangePassword.cshtml.cs — changement du mot de passe (Identity), stylé et traduit.
// Les erreurs de la politique Identity sont déjà traduites (LocalizedIdentityErrorDescriber).
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Models;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Navigation;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class ChangePasswordModel(UserManager<AppUser> users, SignInManager<AppUser> signIn, ILogger<ChangePasswordModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [TempData(Key = IndexModel.StatusKey)]
    public string? Status { get; set; }

    // Chaînes nullables : pas de [Required] implicite (message anglais), les contrôles sont faits ci-dessous
    public class InputModel
    {
        public string? OldPassword { get; set; }
        public string? NewPassword { get; set; }
        public string? ConfirmPassword { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        // Compte sans mot de passe (connexion externe) : rien à changer ici
        return await users.HasPasswordAsync(user) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();

        if (string.IsNullOrEmpty(Input.OldPassword))
            ModelState.AddModelError("Input.OldPassword", "Enter your current password.");
        if (string.IsNullOrEmpty(Input.NewPassword))
            ModelState.AddModelError("Input.NewPassword", "Choose a password.");
        else if (Input.NewPassword.Length is < RegistrationRules.MinPasswordLength or > RegistrationRules.MaxPasswordLength)
            ModelState.AddModelError("Input.NewPassword", "The password must contain between 8 and 100 characters.");
        if (string.IsNullOrEmpty(Input.ConfirmPassword))
            ModelState.AddModelError("Input.ConfirmPassword", "Confirm your password.");
        else if (Input.ConfirmPassword != Input.NewPassword)
            ModelState.AddModelError("Input.ConfirmPassword", "The two passwords do not match.");
        if (!ModelState.IsValid) return Invalid();

        var result = await users.ChangePasswordAsync(user, Input.OldPassword!, Input.NewPassword!);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Code == "PasswordMismatch" ? "Input.OldPassword" : "Input.NewPassword", error.Description);
            return Invalid();
        }

        await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Mot de passe changé.");
        Status = "password-changed";
        // Ouverte depuis React (issue #92) : la page réaffichée garde le retour ; depuis Razor, redirection inchangée
        return RedirectToPage(new { ReturnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext) });
    }

    private PageResult Invalid()
    {
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        // Les mots de passe ne sont jamais réaffichés
        Input = new InputModel();
        return Page();
    }
}
