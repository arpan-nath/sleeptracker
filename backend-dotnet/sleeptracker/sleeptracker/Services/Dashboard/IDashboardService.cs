// Services/Dashboard/IDashboardService.cs — données du tableau de bord d'un utilisateur, déjà calculées.
using sleeptracker.DTOs.Dashboard;

namespace sleeptracker.Services;

public interface IDashboardService
{
    /// <summary>Tableau de bord sur <paramref name="period"/> jours se terminant à <paramref name="today"/> (inclus).</summary>
    Task<DashboardDto> GetAsync(string userId, int period, DateOnly today, CancellationToken cancellationToken = default);
}
