// Areas/Identity/Pages/Account/Manage/TwoFactorAuthentication.cshtml.cs — double authentification (cahier des charges 4.A,
// « 2FA lorsque demandé », issue #50) : état, désactivation, nouveaux codes de récupération, nouvelle clé.
// Ces actions remplacent les pages Identity par défaut Disable2fa, GenerateRecoveryCodes et ResetAuthenticator.
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Models;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class TwoFactorAuthenticationModel(UserManager<AppUser> users, SignInManager<AppUser> signIn,
    ILogger<TwoFactorAuthenticationModel> logger) : PageModel
{
    public const int RecoveryCodeCount = 10;
    public const string RecoveryCodesKey = "RecoveryCodes";

    public bool IsEnabled { get; private set; }
    public int RecoveryCodesLeft { get; private set; }
    public bool IsMachineRemembered { get; private set; }

    [TempData(Key = IndexModel.StatusKey)]
    public string? Status { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        IsEnabled = await users.GetTwoFactorEnabledAsync(user);
        RecoveryCodesLeft = await users.CountRecoveryCodesAsync(user);
        IsMachineRemembered = await signIn.IsTwoFactorClientRememberedAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostDisableAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        await users.SetTwoFactorEnabledAsync(user, false);
        await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Double authentification désactivée.");
        Status = "2fa-disabled";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRecoveryCodesAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        if (!await users.GetTwoFactorEnabledAsync(user)) return RedirectToPage();
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount);
        TempData[RecoveryCodesKey] = codes?.ToArray() ?? [];
        logger.LogInformation("Nouveaux codes de récupération générés.");
        return RedirectToPage("./ShowRecoveryCodes");
    }

    public async Task<IActionResult> OnPostResetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        // Nouvelle clé : l'ancienne application ne donne plus de codes valides, il faut la reconfigurer
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Clé d'authentification réinitialisée.");
        return RedirectToPage("./EnableAuthenticator");
    }

    public async Task<IActionResult> OnPostForgetBrowserAsync()
    {
        if (await users.GetUserAsync(User) is null) return NotFound();
        await signIn.ForgetTwoFactorClientAsync();
        Status = "2fa-browser-forgotten";
        return RedirectToPage();
    }
}
