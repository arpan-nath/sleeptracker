using System.Security.Claims;
namespace sleeptracker.Services;

public static class AdminEquipmentAccess
{
    public const string Policy = "AdministrationMateriel";
    public static IReadOnlyList<string> Roles { get; } = Array.AsReadOnly(new[] { "SuperAdmin", "AdminMateriel" });
    public static bool IsAllowed(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Roles.Any(user.IsInRole);
}
