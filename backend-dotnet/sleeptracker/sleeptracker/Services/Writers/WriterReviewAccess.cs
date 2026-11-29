using System.Security.Claims;
namespace sleeptracker.Services.Writers;
public static class WriterReviewAccess
{
    public const string Policy = "CandidaturesRedacteurs";
    public static readonly string[] Roles = ["SuperAdmin", "AdminUtilisateur"];
    public static bool IsAllowed(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true && Roles.Any(user.IsInRole);
}
