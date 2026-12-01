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
    /// <summary>Un compte promu conserve ses rôles usager ; un admin pur n'en reçoit pas implicitement.</summary>
    public static bool HasUserSpace(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true
        && (!IsAllowed(user) || user.IsInRole("User") || user.IsInRole("Redacteur"));

    /// <summary>Le chemin choisit l'interface, jamais les droits : les autorisations restent propres aux routes.</summary>
    public static bool IsAdminSpace(HttpContext context) => IsAllowed(context.User)
        && (!HasUserSpace(context.User) || context.Request.Path.StartsWithSegments("/Admin")
            || (context.Request.RouteValues["controller"]?.ToString()?.StartsWith("Admin", StringComparison.OrdinalIgnoreCase) ?? false));
}
