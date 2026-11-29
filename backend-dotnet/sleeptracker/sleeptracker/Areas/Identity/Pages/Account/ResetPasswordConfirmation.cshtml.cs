// Areas/Identity/Pages/Account/ResetPasswordConfirmation.cshtml.cs — mot de passe réinitialisé (issue #64).
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ResetPasswordConfirmationModel : PageModel
{
    public void OnGet()
    {
    }
}
