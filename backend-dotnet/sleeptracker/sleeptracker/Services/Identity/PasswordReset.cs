// Services/Identity/PasswordReset.cs — mot de passe oublié (issue #64) : options et courriel de réinitialisation.
// Le lien du courriel part de PasswordReset:PublicBaseUrl, jamais de l'en-tête Host de la requête (qu'un attaquant
// choisit pour détourner le lien) ; en développement seulement, l'adresse de la requête sert de repli.
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Email;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Email;

namespace sleeptracker.Services.Identity;

public sealed class PasswordResetOptions
{
    public const string Section = "PasswordReset";
    public const string RateLimitPolicy = "password-reset";
    public const string TaskName = "password-reset-email";

    /// <summary>Adresse publique de l'app (ex. https://sleeptrack.example), base du lien envoyé par courriel.</summary>
    public string? PublicBaseUrl { get; set; }

    /// <summary>Durée de validité du lien (jeton Identity), en minutes.</summary>
    public int LinkLifetimeMinutes { get; set; } = 120;

    /// <summary>Demandes de lien acceptées par adresse IP pendant <see cref="WindowMinutes"/>.</summary>
    public int MaxRequestsPerWindow { get; set; } = 5;

    public int WindowMinutes { get; set; } = 15;

    /// <summary>URL absolue http(s), sans identifiants ni paramètres.</summary>
    public static bool IsValidBaseUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && !string.IsNullOrEmpty(uri.Host) && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
}

public interface IPasswordResetMailer
{
    /// <summary>
    /// Envoie un lien de réinitialisation si un compte actif utilise ce courriel ; sinon ne fait rien.
    /// Appelé hors de la requête : la page répond pareil et dans le même délai, que le compte existe ou non.
    /// </summary>
    /// <param name="baseUrl">Adresse publique de l'app, sans « / » final.</param>
    /// <param name="culture">Langue de la demande (fr, en, es) : objet et texte du courriel.</param>
    /// <param name="returnUrl">Chemin React (/app/…) quand la demande vient de React : le lien y ramène après la connexion.</param>
    Task SendAsync(string email, string baseUrl, string culture, string? returnUrl = null, CancellationToken cancellationToken = default);
}

public sealed class PasswordResetMailer(
    UserManager<AppUser> users,
    IEmailSender sender,
    IStringLocalizer<SharedResource> localizer,
    IOptions<PasswordResetOptions> options,
    ILogger<PasswordResetMailer> logger) : IPasswordResetMailer
{
    public const string ResetPath = "/Identity/Account/ResetPassword";

    public async Task SendAsync(string email, string baseUrl, string culture, string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(email);
        // Courriel inconnu, compte suspendu ou désactivé : aucun courriel, et rien dans le journal qui identifie l'adresse
        if (user is null || user.Status != AccountStatus.Active || string.IsNullOrWhiteSpace(user.Email))
        {
            logger.LogInformation("Demande de réinitialisation sans compte actif : aucun courriel envoyé.");
            return;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = $"{baseUrl.TrimEnd('/')}{ResetPath}?code={code}";
        if (!string.IsNullOrEmpty(returnUrl))
            link += $"&returnUrl={Uri.EscapeDataString(returnUrl)}";

        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            var message = new EmailMessage(
                user.Email,
                localizer["Reset your SleepTrack password"],
                string.Join("\n\n",
                    localizer["Hello,"].Value,
                    localizer["Someone asked to reset the password of your SleepTrack account. To choose a new password, open this link:"].Value,
                    link,
                    localizer["This link expires in {0} minutes and works only once.", options.Value.LinkLifetimeMinutes].Value,
                    localizer["If you did not ask for this, ignore this email: your password stays the same."].Value));

            var status = await sender.SendAsync(message, cancellationToken);
            if (status == EmailSendStatus.Sent)
                logger.LogInformation("Lien de réinitialisation envoyé à l'utilisateur {UserId}.", user.Id);
            else
                logger.LogError("Lien de réinitialisation non envoyé à l'utilisateur {UserId} : {Status}.", user.Id, status);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }
}
