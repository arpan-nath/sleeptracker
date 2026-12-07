// Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs — demande d'un lien de réinitialisation (issue #64).
// Même réponse que le courriel existe ou non ; l'envoi se fait hors de la requête (même délai de réponse).
// Les envois sont limités par adresse IP (politique « password-reset », Program.cs).
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Background;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Navigation;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
[EnableRateLimiting(PasswordResetOptions.RateLimitPolicy)]
public class ForgotPasswordModel(
    IBackgroundTaskQueue queue,
    IOptions<PasswordResetOptions> options,
    IOptions<IdentityServerSettings> identityServer,
    IWebHostEnvironment environment,
    ILogger<ForgotPasswordModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>Trop de demandes depuis cette adresse IP (retour de la limite de débit).</summary>
    public bool Limited { get; private set; }

    public int WindowMinutes => options.Value.WindowMinutes;

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = string.Empty;
    }

    public void OnGet(bool limited = false)
    {
        Limited = limited;
        if (limited) Response.StatusCode = StatusCodes.Status429TooManyRequests;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        Input.Email = Input.Email?.Trim() ?? string.Empty;
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return Page();
        }

        if (PublicBaseUrl() is { } baseUrl)
        {
            var email = Input.Email;
            var culture = CultureInfo.CurrentUICulture.Name;
            // Demande faite depuis React : le lien garde le retour vers React, s'il s'ouvre sur une origine qui sert React
            // (IdentityServer:ReactOrigins). Hors développement, l'adresse publique y figure quand l'app sert React. En
            // développement (et tests d'intégration), une adresse locale qui ne sert pas React (le backend) est remplacée
            // par l'origine de Vite, si elle est autorisée. Sinon, le lien garde son adresse, sans retour React : une
            // adresse publique (ex. un tunnel) doit rester joignable depuis un autre appareil.
            var returnUrl = await IdentityNavigation.ReactReturnUrlAsync(HttpContext);
            var linkBase = baseUrl;
            if (returnUrl is not null && identityServer.Value.MatchReactOrigin(baseUrl) is null)
            {
                // Le jeton ne doit jamais circuler en clair sur le réseau : origine HTTPS, ou HTTP sur la machine locale
                if ((environment.IsDevelopment() || environment.IsEnvironment("Testing")) && new Uri(baseUrl).IsLoopback
                    && identityServer.Value.MatchReactOrigin(Request.Headers.Origin.ToString()) is { } reactOrigin
                    && new Uri(reactOrigin) is var origin && (origin.Scheme == Uri.UriSchemeHttps || origin.IsLoopback))
                    linkBase = reactOrigin;
                else
                    returnUrl = null;
            }
            await queue.EnqueueAsync(PasswordResetOptions.TaskName,
                (services, ct) => services.GetRequiredService<IPasswordResetMailer>().SendAsync(email, linkBase, culture, returnUrl, ct),
                cancellationToken);
        }
        else
        {
            logger.LogWarning("PasswordReset:PublicBaseUrl n'est pas configurée : aucun lien de réinitialisation envoyé.");
        }

        var react = await IdentityNavigation.IsReactAsync(HttpContext);
        return RedirectToPage("./ForgotPasswordConfirmation", new { returnUrl = react ? Request.Query["ReturnUrl"].ToString() : null });
    }

    /// <summary>Adresse configurée ; en développement seulement, celle de la requête.</summary>
    private string? PublicBaseUrl() =>
        PasswordResetOptions.IsValidBaseUrl(options.Value.PublicBaseUrl) ? options.Value.PublicBaseUrl!.TrimEnd('/')
        : environment.IsDevelopment() ? $"{Request.Scheme}://{Request.Host}{Request.PathBase}"
        : null;
}
