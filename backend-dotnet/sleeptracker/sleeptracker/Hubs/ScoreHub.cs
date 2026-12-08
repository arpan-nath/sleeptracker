// Hubs/ScoreHub.cs — canal temps réel des scores (/hubs/score). Le serveur seul envoie (« ScoreUpdated ») :
// aucune méthode appelable par le client. Chaque message va à un seul utilisateur (Clients.User), jamais à tous.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using sleeptracker.Services.Identity;

namespace sleeptracker.Hubs;

// Connexion par le cookie Identity (pages Razor) ou par un jeton d'accès avec la portée « sleeptrack.api »
// (client React, ?access_token= recopié par HubAccessToken). L'utilisateur SignalR vient de UserIdProvider.
[Authorize(Policy = ApiAuth.HubPolicy)]
public class ScoreHub : Hub
{
    public const string Path = "/hubs/score";

    /// <summary>Nom du message reçu par le client : liste de ScoreUpdatedMessage, triée par date.</summary>
    public const string ScoreUpdated = "ScoreUpdated";

    /// <summary>Rapport premium terminé ou en échec : { reportId, status: "ready" | "failed" }.</summary>
    public const string ReportUpdated = "ReportUpdated";

    /// <summary>Demande d'assistance modifiée (réponse du support, résolution, lecture) : { requestId, unread } (#109).</summary>
    public const string SupportUpdated = "SupportUpdated";
}
