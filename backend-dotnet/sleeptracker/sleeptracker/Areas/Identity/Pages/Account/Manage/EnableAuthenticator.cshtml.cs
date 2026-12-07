// Areas/Identity/Pages/Account/Manage/EnableAuthenticator.cshtml.cs — activation de la double authentification :
// QR code et clé de l'application, puis vérification d'un premier code avant d'activer (issue #50).
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Models;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Navigation;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class EnableAuthenticatorModel(UserManager<AppUser> users, SignInManager<AppUser> signIn, ILogger<EnableAuthenticatorModel> logger) : PageModel
{
    public string SharedKey { get; private set; } = string.Empty;
    public string QrSvg { get; private set; } = string.Empty;

    [BindProperty]
    public string? Code { get; set; }

    [TempData(Key = IndexModel.StatusKey)]
    public string? Status { get; set; }

    /// <summary>Retour React validé (chemin local /app/…) ; null depuis Razor (issue #92).</summary>
    public string? ReturnUrl { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        ReturnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext);
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        await LoadAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        ReturnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext);
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();

        // Espaces et tirets acceptés (« 123 456 »)
        var code = (Code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
        if (code.Length != 6 || !code.All(char.IsAsciiDigit))
            ModelState.AddModelError(nameof(Code), "Enter the 6-digit code shown in your app.");
        else if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code))
            ModelState.AddModelError(nameof(Code), "This code is not valid. Check the time on your phone and try the new code.");
        if (!ModelState.IsValid)
        {
            await LoadAsync(user);
            Code = null;
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return Page();
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Double authentification activée.");
        Status = "2fa-enabled";
        // Premiers codes de récupération seulement s'il n'en reste aucun (réactivation : les anciens restent valides)
        if (await users.CountRecoveryCodesAsync(user) == 0)
        {
            var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, TwoFactorAuthenticationModel.RecoveryCodeCount);
            TempData[TwoFactorAuthenticationModel.RecoveryCodesKey] = codes?.ToArray() ?? [];
            return RedirectToPage("./ShowRecoveryCodes", new { ReturnUrl });
        }
        return RedirectToPage("./TwoFactorAuthentication", new { ReturnUrl });
    }

    private async Task LoadAsync(AppUser user)
    {
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            // La nouvelle clé change le SecurityStamp : conserver la session qui configure la 2FA.
            await signIn.RefreshSignInAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user) ?? string.Empty;
        }
        SharedKey = AuthenticatorSetup.FormatKey(key);
        QrSvg = AuthenticatorSetup.QrSvg(AuthenticatorSetup.Uri(user.Email ?? user.UserName ?? string.Empty, key));
    }
}
