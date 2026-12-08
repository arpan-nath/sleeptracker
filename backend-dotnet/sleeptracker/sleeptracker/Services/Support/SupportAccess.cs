using System.Security.Claims;

namespace sleeptracker.Services.Support;

/// <summary>Membres du support (#109) : mêmes rôles que la revue des candidatures, relus en base par le service.</summary>
public static class SupportAccess
{
    public const string Policy = "Support";
    public static IReadOnlyList<string> Roles { get; } = Array.AsReadOnly(new[] { "SuperAdmin", "AdminUtilisateur" });
    public static bool IsAllowed(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true && Roles.Any(user.IsInRole);
}
