// Controllers/Api/DashboardApiController.cs — tableau de bord de l'utilisateur connecté (/api/dashboard),
// mêmes données que /Dashboard (IDashboardService), pour le client React.
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Dashboard;
using sleeptracker.Services;

namespace sleeptracker.Controllers.Api;

[Route("api/dashboard")]
public sealed class DashboardApiController(
    IDashboardService dashboard, IUserClock userClock, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    /// <summary>
    /// Tableau de bord sur 7, 30 ou 90 jours se terminant aujourd'hui (fuseau de l'utilisateur).
    /// Toute autre période devient 7 jours ; <c>period</c> dans la réponse donne la période utilisée.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    public async Task<DashboardDto> Get([FromQuery] int period = DashboardPeriods.Default, CancellationToken cancellationToken = default)
    {
        var today = await userClock.GetTodayAsync(UserId, cancellationToken);
        return await dashboard.GetAsync(UserId, period, today, cancellationToken);
    }
}
