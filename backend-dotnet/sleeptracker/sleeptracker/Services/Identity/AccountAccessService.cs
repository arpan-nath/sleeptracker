using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
namespace sleeptracker.Services.Identity;

/// <summary>
/// Ce que l'en-tête du client React affiche pour le compte connecté (issue #86), comme _Header.cshtml :
/// nom affiché (nom d'utilisateur avant le « @ »), lien « Mes articles » pour un rédacteur, lien vers l'administration.
/// HasUserSpace et Administration : menus de l'espace usager et de l'administration React, comme _AdminLayout.cshtml.
/// Ce ne sont que des menus : chaque API refait ses contrôles.
/// </summary>
public sealed record AccountAccessDto(bool CanAccessAdministration, string DisplayName, bool IsWriter,
    bool HasUserSpace = false, AdminSectionsDto? Administration = null);

/// <summary>Sections de l'administration ouvertes au compte (mêmes rôles que les politiques Razor).</summary>
public sealed record AdminSectionsDto(bool Articles, bool Equipment, bool Users, bool WriterApplications, bool Audit, bool Support = false);
public interface IAccountAccessService
{
    Task<AccountAccessDto> GetAsync(string userId, CancellationToken ct = default);
}
public sealed class AccountAccessService(ApplicationDbContext db) : IAccountAccessService
{
    public const string WriterRole = "Redacteur";

    public async Task<AccountAccessDto> GetAsync(string userId, CancellationToken ct = default)
    {
        var roles = await db.UserRoles.Where(ur => ur.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
            .ToListAsync(ct);
        var userName = await db.Users.Where(u => u.Id == userId).Select(u => u.UserName).SingleOrDefaultAsync(ct);
        var admin = roles.Any(AdminAccess.Roles.Contains);
        return new(
            admin,
            userName?.Split('@')[0] ?? string.Empty,
            roles.Contains(WriterRole),
            roles.Contains("User") || roles.Contains(WriterRole),
            admin ? new(AdminArticleAccess.Roles.Any(roles.Contains), AdminEquipmentAccess.Roles.Any(roles.Contains),
                AdminUserAccess.Roles.Any(roles.Contains), sleeptracker.Services.Writers.WriterReviewAccess.Roles.Any(roles.Contains),
                AdminAuditAccess.Roles.Any(roles.Contains), sleeptracker.Services.Support.SupportAccess.Roles.Any(roles.Contains)) : null);
    }
}
