// Areas/Identity/Pages/Account/Manage/ShowRecoveryCodes.cshtml.cs — codes de récupération, affichés une seule fois
// juste après leur création (TempData), jamais relus ensuite.
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class ShowRecoveryCodesModel : PageModel
{
    public IReadOnlyList<string> RecoveryCodes { get; private set; } = [];

    public IActionResult OnGet()
    {
        if (TempData[TwoFactorAuthenticationModel.RecoveryCodesKey] is not string[] { Length: > 0 } codes)
            return RedirectToPage("./TwoFactorAuthentication");
        RecoveryCodes = codes;
        return Page();
    }
}
