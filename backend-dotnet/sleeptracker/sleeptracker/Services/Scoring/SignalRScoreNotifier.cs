// Services/Scoring/SignalRScoreNotifier.cs — envoie les scores recalculés aux connexions de l'utilisateur concerné.
using Microsoft.AspNetCore.SignalR;
using sleeptracker.DTOs.Scoring;
using sleeptracker.Hubs;

namespace sleeptracker.Services.Scoring;

public sealed class SignalRScoreNotifier(IHubContext<ScoreHub> hub) : IScoreNotifier
{
    public Task ScoreUpdatedAsync(string userId, IReadOnlyList<ScoreUpdatedMessage> scores, CancellationToken cancellationToken = default) =>
        scores.Count == 0
            ? Task.CompletedTask
            : hub.Clients.User(userId).SendAsync(ScoreHub.ScoreUpdated, scores, cancellationToken);
}
