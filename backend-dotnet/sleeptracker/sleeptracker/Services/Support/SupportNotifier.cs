// Services/Support/SupportNotifier.cs — prévient l'utilisateur d'un changement dans ses demandes d'assistance (#109)
// par le hub /hubs/score (message « SupportUpdated » : { requestId, unread }). Sans connexion SignalR, le compteur et
// le fil sont à jour au prochain chargement.
using Microsoft.AspNetCore.SignalR;
using sleeptracker.Hubs;

namespace sleeptracker.Services.Support;

public interface ISupportNotifier
{
    /// <param name="unread">Nombre de demandes avec une réponse non lue.</param>
    Task SupportUpdatedAsync(string userId, int requestId, int unread, CancellationToken cancellationToken = default);
}

public sealed class SignalRSupportNotifier(IHubContext<ScoreHub> hub) : ISupportNotifier
{
    public Task SupportUpdatedAsync(string userId, int requestId, int unread, CancellationToken cancellationToken = default) =>
        hub.Clients.User(userId).SendAsync(ScoreHub.SupportUpdated, new { requestId, unread }, cancellationToken);
}
