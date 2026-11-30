using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace sleeptracker.Services.Identity;

/// <summary>
/// Signale par un en-tête les refus dus à un rôle administratif confirmé (<see cref="UserSpaceHandler.AdminSpaceReason"/>),
/// pour que le client React ne quitte vers /Admin que dans ce cas. Les autres 403 (ex. compte suspendu)
/// restent des erreurs ordinaires.
/// </summary>
public sealed class UserSpaceDeniedResultHandler : IAuthorizationMiddlewareResultHandler
{
    public const string Header = "X-SleepTrack-Space";
    public const string AdminSpace = "admin";

    private readonly AuthorizationMiddlewareResultHandler fallback = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden &&
            authorizeResult.AuthorizationFailure?.FailureReasons.Any(r => r.Message == UserSpaceHandler.AdminSpaceReason) == true)
            context.Response.Headers[Header] = AdminSpace;
        return fallback.HandleAsync(next, context, policy, authorizeResult);
    }
}
