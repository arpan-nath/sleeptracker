// Areas/Identity/Pages/Account/Manage/ShowRecoveryCodes.cshtml.cs — codes de récupération, affichés une seule fois
// juste après leur création (TempData), jamais relus ensuite.
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.Services.Navigation;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class ShowRecoveryCodesModel : PageModel
{
    public IReadOnlyList<string> RecoveryCodes { get; private set; } = [];

    /// <summary>Retour React validé (chemin local /app/…) ; null depuis Razor (issue #92).</summary>
    public string? ReturnUrl { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        ReturnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext);
        if (TempData[TwoFactorAuthenticationModel.RecoveryCodesKey] is not string[] { Length: > 0 } codes)
            return RedirectToPage("./TwoFactorAuthentication", new { ReturnUrl });
        RecoveryCodes = codes;
        return Page();
    }
}
