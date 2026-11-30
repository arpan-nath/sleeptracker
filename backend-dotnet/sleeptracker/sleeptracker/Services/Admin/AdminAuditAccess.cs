using System.Security.Claims;

namespace sleeptracker.Services;

/// <summary>Accès au journal d'audit administratif et portée des catégories visibles selon le rôle.</summary>
public static class AdminAuditAccess
{
    public const string Policy = "AdministrationAudit";
    public static IReadOnlyList<string> Roles { get; } = Array.AsReadOnly(new[] { "SuperAdmin", "GestionnaireAdministrateur", "AdminUtilisateur" });
    public static IReadOnlyList<string> FullAuditRoles { get; } = Array.AsReadOnly(new[] { "SuperAdmin", "GestionnaireAdministrateur" });

    public static bool IsAllowed(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Roles.Any(user.IsInRole);

    public static bool CanViewAllCategories(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && FullAuditRoles.Any(user.IsInRole);

    public static bool CanViewUserAudit(IReadOnlyCollection<string> roles) =>
        Roles.Any(roles.Contains);

    public static bool CanViewAllCategories(IReadOnlyCollection<string> roles) =>
        FullAuditRoles.Any(roles.Contains);
}
