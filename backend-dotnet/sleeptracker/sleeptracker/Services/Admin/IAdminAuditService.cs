using sleeptracker.DTOs.Admin;

namespace sleeptracker.Services;

public interface IAdminAuditService
{
    Task<AdminAuditPageDto> SearchAsync(string actorId, AdminAuditQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<AdminAuditEntryDto>> GetRecentAsync(string actorId, int take = 8, CancellationToken ct = default);
    Task<IReadOnlyList<AdminAuditEntryDto>> GetForUserAsync(string actorId, string targetUserId, int take = 10, CancellationToken ct = default);
}
