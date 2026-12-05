// Controllers/Api/AccountSessionApiController.cs — le navigateur a-t-il déjà une session de l'app (cookie Identity) ?
// Sert au client React sur le catalogue public Matériel (issue #86) : son jeton vit en mémoire seulement, donc après un
// chargement complet de /app/equipment il ne sait pas qu'un membre est connecté. Avec une session, il refait la connexion
// OpenID Connect (sans mot de passe) ; sinon il garde le mode visiteur. Aucune donnée personnelle n'est renvoyée.
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers.Api;

[ApiController]
[AllowAnonymous]
[Route("api/account/session")]
public sealed class AccountSessionApiController : ControllerBase
{
    public sealed record SessionDto(bool SignedIn);

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<SessionDto> Get()
    {
        var session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        // Membre seulement : un compte d'administration sans espace membre reste en mode visiteur sur l'écran React
        return new SessionDto(session.Succeeded && session.Principal is { } user && AdminAccess.HasUserSpace(user));
    }
}
