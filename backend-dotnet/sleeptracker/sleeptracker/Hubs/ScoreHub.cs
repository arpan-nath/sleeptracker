// Hubs/ScoreHub.cs — canal temps réel des scores (/hubs/score). Le serveur seul envoie (« ScoreUpdated ») :
// aucune méthode appelable par le client. Chaque message va à un seul utilisateur (Clients.User), jamais à tous.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace sleeptracker.Hubs;

// Connexion par le cookie d'Identity ; l'utilisateur SignalR est le claim NameIdentifier (Id de AppUser).
// TODO (phase 8) : accepter aussi un jeton JWT (client React) : JwtBearerEvents.OnMessageReceived qui lit
// « access_token » dans la query string pour les requêtes vers /hubs/score.
[Authorize]
public class ScoreHub : Hub
{
    public const string Path = "/hubs/score";

    /// <summary>Nom du message reçu par le client : liste de ScoreUpdatedMessage, triée par date.</summary>
    public const string ScoreUpdated = "ScoreUpdated";
}
