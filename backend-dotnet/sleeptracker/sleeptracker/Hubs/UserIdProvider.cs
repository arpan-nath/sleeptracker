// Hubs/UserIdProvider.cs — identifiant SignalR de l'utilisateur : NameIdentifier (cookie des pages Razor)
// ou « sub » (jeton d'accès du client React). Clients.User(userId) atteint ainsi les deux.
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace sleeptracker.Hubs;

public sealed class UserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        connection.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? connection.User.FindFirstValue("sub");
}
