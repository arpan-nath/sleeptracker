using sleeptracker.DTOs.Admin;
namespace sleeptracker.Services;
public interface IAdminUserService
{
    Task<AdminUserPageDto> SearchAsync(string? search, int page, CancellationToken ct = default, string? roleFilter = null, sleeptracker.Enums.AccountStatus? status = null);
    Task<AdminUserDetailDto?> GetAsync(string actorId, string targetId, CancellationToken ct = default);
    Task<AdminUserChangeStatus> ChangeStatusAsync(string actorId, string targetId, bool suspended, CancellationToken ct = default);
    /// <param name="expectedVersion">Version du compte (ConcurrencyStamp) vue à la confirmation : Conflict si elle a changé (#74).</param>
    Task<AdminUserChangeStatus> ChangeRoleAsync(string actorId, string targetId, string role, bool assigned, CancellationToken ct = default, string? expectedVersion = null);
}
