// Services/Support/SupportNotifier.cs — avis en temps réel de l'assistance (#109).
// Utilisateur : hub /hubs/score, message « SupportUpdated » : { requestId, unread, reason }. reason : « reply » (nouvelle
// réponse du support), « read » (lue, autre onglet) ou « resolved ».
// Support : hub /hubs/support, message « SupportQueueUpdated » : { requestId, open, reason }. reason : « created »
// (nouvelle demande), « reply » (l'utilisateur a répondu), « answered » (un membre du support a répondu) ou « resolved ».
// Sans connexion SignalR, compteurs et fils sont à jour au prochain chargement.
using Microsoft.AspNetCore.SignalR;
using sleeptracker.Hubs;

namespace sleeptracker.Services.Support;

public interface ISupportNotifier
{
    /// <param name="unread">Nombre de demandes avec une réponse non lue (toutes demandes confondues).</param>
    /// <param name="reason">Ce qui a changé : seul « reply » annonce une nouvelle réponse sur le fil ouvert.</param>
    Task SupportUpdatedAsync(string userId, int requestId, int unread, string reason, CancellationToken cancellationToken = default);

    /// <param name="staffIds">Membres actifs du support, relus en base.</param>
    /// <param name="open">Nombre de demandes qui attendent une réponse du support.</param>
    Task SupportQueueUpdatedAsync(IReadOnlyList<string> staffIds, int requestId, int open, string reason,
        CancellationToken cancellationToken = default);
}

public sealed class SignalRSupportNotifier(IHubContext<ScoreHub> users, IHubContext<SupportHub> staff) : ISupportNotifier
{
    public Task SupportUpdatedAsync(string userId, int requestId, int unread, string reason, CancellationToken cancellationToken = default) =>
        users.Clients.User(userId).SendAsync(ScoreHub.SupportUpdated, new { requestId, unread, reason }, cancellationToken);

    public Task SupportQueueUpdatedAsync(IReadOnlyList<string> staffIds, int requestId, int open, string reason,
        CancellationToken cancellationToken = default) =>
        staffIds.Count == 0
            ? Task.CompletedTask
            : staff.Clients.Users(staffIds).SendAsync(SupportHub.SupportQueueUpdated, new { requestId, open, reason }, cancellationToken);
}
