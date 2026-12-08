// Hubs/HubAccessToken.cs — les navigateurs ne peuvent pas ajouter d'en-tête Authorization à une connexion WebSocket :
// le client SignalR envoie alors le jeton dans ?access_token=. On le recopie dans l'en-tête, pour les hubs seulement.
namespace sleeptracker.Hubs;

public static class HubAccessToken
{
    public static Task CopyToAuthorizationHeader(HttpContext context, Func<Task> next)
    {
        if ((context.Request.Path.StartsWithSegments(ScoreHub.Path) || context.Request.Path.StartsWithSegments(SupportHub.Path))
            && !context.Request.Headers.ContainsKey("Authorization")
            && context.Request.Query["access_token"] is { Count: 1 } token
            && !string.IsNullOrEmpty(token[0]))
        {
            context.Request.Headers.Authorization = $"Bearer {token[0]}";
        }
        return next();
    }
}
