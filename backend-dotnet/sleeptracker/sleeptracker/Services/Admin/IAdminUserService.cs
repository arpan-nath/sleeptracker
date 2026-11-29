using sleeptracker.DTOs.Admin;
namespace sleeptracker.Services;
public interface IAdminUserService
{
    Task<AdminUserPageDto> SearchAsync(string? search, int page, CancellationToken ct = default);
    Task<AdminUserDetailDto?> GetAsync(string actorId, string targetId, CancellationToken ct = default);
    Task<AdminUserChangeStatus> ChangeStatusAsync(string actorId, string targetId, bool suspended, CancellationToken ct = default);
    Task<AdminUserChangeStatus> ChangeRoleAsync(string actorId, string targetId, string role, bool assigned, CancellationToken ct = default);
}
