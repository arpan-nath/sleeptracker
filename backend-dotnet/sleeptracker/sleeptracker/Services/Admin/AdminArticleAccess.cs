using System.Security.Claims;

namespace sleeptracker.Services;

public static class AdminArticleAccess
{
    public const string Policy = "AdministrationArticles";
    public static IReadOnlyList<string> Roles { get; } = Array.AsReadOnly(new[] { "SuperAdmin", "AdminArticle" });
    public static bool IsAllowed(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Roles.Any(user.IsInRole);
}
