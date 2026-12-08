// Hubs/SupportHub.cs — canal temps réel de l'équipe de support (/hubs/support, #109). Le serveur seul envoie
// (« SupportQueueUpdated ») : aucune méthode appelable par le client. Distinct de /hubs/score, qui exige l'espace usager :
// un compte d'administration sans espace usager doit aussi recevoir les nouvelles demandes.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using sleeptracker.Services.Identity;

namespace sleeptracker.Hubs;

// Cookie Identity (administration Razor) ou jeton d'accès « sleeptrack.api » (administration React), rôles du support
// relus en base à la connexion. Chaque message vise les membres du support, relus en base au moment de l'envoi.
[Authorize(Policy = ApiAuth.SupportHubPolicy)]
public class SupportHub : Hub
{
    public const string Path = "/hubs/support";

    /// <summary>File du support modifiée : { requestId, open, reason }. open = demandes qui attendent le support.</summary>
    public const string SupportQueueUpdated = "SupportQueueUpdated";
}
