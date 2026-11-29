// Areas/Identity/Pages/Account/ForgotPasswordConfirmation.cshtml.cs — après une demande de lien (issue #64) :
// le même message, que l'adresse corresponde à un compte ou non.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ForgotPasswordConfirmationModel(IOptions<PasswordResetOptions> options) : PageModel
{
    public int LinkLifetimeMinutes => options.Value.LinkLifetimeMinutes;

    public void OnGet()
    {
    }
}
