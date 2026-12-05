using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;

namespace sleeptracker.Services;

/// <summary>Matrice des statistiques ; les rôles sont relus en base et leurs accès se cumulent.</summary>
public sealed record AdminStatisticsAccess(bool Accounts, bool Reports, bool Credits, bool Articles)
{
    public static AdminStatisticsAccess All { get; } = new(true, true, true, true);
    public bool HasPeriodStatistics => Accounts || Reports || Credits || Articles;

    public static async Task<AdminStatisticsAccess> ForAsync(ApplicationDbContext db, string actorId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == actorId && u.Status == AccountStatus.Active, ct))
            throw new UnauthorizedAccessException();
        var roles = await AdminAuditService.RolesAsync(db, actorId, ct);
        if (!roles.Any(AdminAccess.Roles.Contains)) throw new UnauthorizedAccessException();
        var super = roles.Contains("SuperAdmin");
        return new(super || roles.Contains("AdminUtilisateur") || roles.Contains("GestionnaireAdministrateur"),
            super || roles.Contains("AdminUtilisateur"), super, super || roles.Contains("AdminArticle"));
    }
}
