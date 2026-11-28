// Services/Identity/HiddenAccountPages.cs — pages « Manage » de l'UI Identity par défaut qui ne sont pas proposées
// (issue #32) : changement de courriel, connexions externes, anciennes pages d'export et de suppression remplacées par
// « Mes données », et pages 2FA remplacées par les actions de TwoFactorAuthentication (issue #50). Elles répondent 404.
namespace sleeptracker.Services.Identity;

public static class HiddenAccountPages
{
    private const string Prefix = "/Identity/Account/Manage/";

    private static readonly string[] Pages =
    [
        "Email", "ExternalLogins", "SetPassword",
        "ResetAuthenticator", "Disable2fa", "GenerateRecoveryCodes",
        "DownloadPersonalData", "DeletePersonalData"
    ];

    public static bool IsHidden(PathString path) =>
        Pages.Any(page => path.Equals(Prefix + page, StringComparison.OrdinalIgnoreCase)
                          || path.StartsWithSegments(Prefix + page, StringComparison.OrdinalIgnoreCase));
}
