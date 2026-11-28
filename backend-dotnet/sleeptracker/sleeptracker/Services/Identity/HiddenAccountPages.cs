// Services/Identity/HiddenAccountPages.cs — pages « Manage » de l'UI Identity par défaut qui ne sont pas proposées
// (issue #32) : changement de courriel, double authentification (réactivée avec l'issue #50), connexions externes,
// et anciennes pages d'export et de suppression remplacées par « Mes données ». Elles répondent 404.
namespace sleeptracker.Services.Identity;

public static class HiddenAccountPages
{
    private const string Prefix = "/Identity/Account/Manage/";

    private static readonly string[] Pages =
    [
        "Email", "ExternalLogins", "SetPassword",
        "TwoFactorAuthentication", "EnableAuthenticator", "ResetAuthenticator", "Disable2fa",
        "GenerateRecoveryCodes", "ShowRecoveryCodes",
        "DownloadPersonalData", "DeletePersonalData"
    ];

    public static bool IsHidden(PathString path) =>
        Pages.Any(page => path.Equals(Prefix + page, StringComparison.OrdinalIgnoreCase)
                          || path.StartsWithSegments(Prefix + page, StringComparison.OrdinalIgnoreCase));
}
