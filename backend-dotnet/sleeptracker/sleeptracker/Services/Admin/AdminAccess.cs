using System.Security.Claims;

namespace sleeptracker.Services;

/// <summary>Accès à l'accueil commun ; les opérations spécialisées gardent leurs propres restrictions.</summary>
public static class AdminAccess
{
    public const string Policy = "Administration";
    public static IReadOnlyList<string> Roles { get; } = Array.AsReadOnly(new[]
    {
        "SuperAdmin", "GestionnaireAdministrateur", "AdminUtilisateur", "AdminMateriel", "AdminArticle"
    });

    public static bool IsAllowed(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Roles.Any(user.IsInRole);
}
