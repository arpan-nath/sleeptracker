using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
namespace sleeptracker.Services.Identity;

public sealed record AccountAccessDto(bool CanAccessAdministration);
public interface IAccountAccessService
{
    Task<AccountAccessDto> GetAsync(string userId, CancellationToken ct = default);
}
public sealed class AccountAccessService(ApplicationDbContext db) : IAccountAccessService
{
    public async Task<AccountAccessDto> GetAsync(string userId, CancellationToken ct = default) => new(
        await db.UserRoles.AnyAsync(ur => ur.UserId == userId && db.Roles.Any(r => r.Id == ur.RoleId && AdminAccess.Roles.Contains(r.Name!)), ct));
}
