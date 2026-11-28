// Services/Reports/ReportNotifier.cs — prévient l'utilisateur qu'un rapport est prêt ou a échoué (hub /hubs/score,
// message « ReportUpdated »). Sans connexion SignalR, la page « Mes rapports » affiche l'état au prochain chargement.
using Microsoft.AspNetCore.SignalR;
using sleeptracker.Hubs;

namespace sleeptracker.Services.Reports;

public interface IReportNotifier
{
    Task ReportUpdatedAsync(string userId, int reportId, bool ready, CancellationToken cancellationToken = default);
}

public sealed class SignalRReportNotifier(IHubContext<ScoreHub> hub) : IReportNotifier
{
    public Task ReportUpdatedAsync(string userId, int reportId, bool ready, CancellationToken cancellationToken = default) =>
        hub.Clients.User(userId).SendAsync(ScoreHub.ReportUpdated,
            new { reportId, status = ready ? "ready" : "failed" }, cancellationToken);
}
