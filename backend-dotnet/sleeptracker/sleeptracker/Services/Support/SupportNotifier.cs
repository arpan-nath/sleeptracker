// Services/Support/SupportNotifier.cs — prévient l'utilisateur d'un changement dans ses demandes d'assistance (#109)
// par le hub /hubs/score (message « SupportUpdated » : { requestId, unread, reason }). reason : « reply » (nouvelle
// réponse du support), « read » (lue, autre onglet) ou « resolved ». Sans connexion SignalR, le compteur et le fil sont
// à jour au prochain chargement.
using Microsoft.AspNetCore.SignalR;
using sleeptracker.Hubs;

namespace sleeptracker.Services.Support;

public interface ISupportNotifier
{
    /// <param name="unread">Nombre de demandes avec une réponse non lue (toutes demandes confondues).</param>
    /// <param name="reason">Ce qui a changé : seul « reply » annonce une nouvelle réponse sur le fil ouvert.</param>
    Task SupportUpdatedAsync(string userId, int requestId, int unread, string reason, CancellationToken cancellationToken = default);
}

public sealed class SignalRSupportNotifier(IHubContext<ScoreHub> hub) : ISupportNotifier
{
    public Task SupportUpdatedAsync(string userId, int requestId, int unread, string reason, CancellationToken cancellationToken = default) =>
        hub.Clients.User(userId).SendAsync(ScoreHub.SupportUpdated, new { requestId, unread, reason }, cancellationToken);
}
