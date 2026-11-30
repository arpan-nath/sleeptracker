using System.Security.Claims;
namespace sleeptracker.Services;

public static class AdminUserAccess
{
    public const string Policy = "AdministrationUtilisateurs";
    public static IReadOnlyList<string> Roles { get; } = Array.AsReadOnly(new[] { "SuperAdmin", "GestionnaireAdministrateur", "AdminUtilisateur" });
    public static bool IsAllowed(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true && Roles.Any(user.IsInRole);
    public static readonly string[] SpecializedRoles = ["AdminUtilisateur", "AdminMateriel", "AdminArticle"];
    /// <summary>Rôles dont l'attribution passe par une page de confirmation explicite (#74).</summary>
    public static readonly string[] PrivilegedRoles = ["SuperAdmin", "GestionnaireAdministrateur"];
    public static bool CanManage(IReadOnlyCollection<string> actor, IReadOnlyCollection<string> target) =>
        actor.Contains("SuperAdmin") || (actor.Contains("GestionnaireAdministrateur") && !target.Contains("SuperAdmin") && !target.Contains("GestionnaireAdministrateur"))
        || (actor.Contains("AdminUtilisateur") && !target.Any(AdminAccess.Roles.Contains));
    public static bool CanChangeRole(IReadOnlyCollection<string> actor, string role) =>
        actor.Contains("SuperAdmin") || (actor.Contains("GestionnaireAdministrateur") && SpecializedRoles.Contains(role));
}
