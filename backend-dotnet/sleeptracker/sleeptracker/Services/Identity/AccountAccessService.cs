using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
namespace sleeptracker.Services.Identity;

/// <summary>
/// Ce que l'en-tête du client React affiche pour le compte connecté (issue #86), comme _Header.cshtml :
/// nom affiché (nom d'utilisateur avant le « @ »), lien « Mes articles » pour un rédacteur, lien vers l'administration.
/// </summary>
public sealed record AccountAccessDto(bool CanAccessAdministration, string DisplayName, bool IsWriter);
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
        return new(
            roles.Any(AdminAccess.Roles.Contains),
            userName?.Split('@')[0] ?? string.Empty,
            roles.Contains(WriterRole));
    }
}
