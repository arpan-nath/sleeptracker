using sleeptracker.DTOs.Admin;

namespace sleeptracker.Services;

public interface IAdminOverviewService
{
    Task<AdminOverviewDto> GetAsync(CancellationToken cancellationToken = default);
    Task<AdminOverviewDto> GetAsync(string actorId, CancellationToken cancellationToken = default);
}
