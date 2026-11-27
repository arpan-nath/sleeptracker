// Services/Identity/NameIdentifierClaimsFactory.cs — avec AddAspNetIdentity, Duende produit la session Identity avec
// les claims OpenID Connect (« sub », « name », « role ») au lieu de ClaimTypes.NameIdentifier. Les contrôleurs Razor
// lisent NameIdentifier : ce décorateur l'ajoute (même valeur que « sub ») pour qu'ils fonctionnent comme avant.
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using sleeptracker.Models;

namespace sleeptracker.Services.Identity;

public sealed class NameIdentifierClaimsFactory(IUserClaimsPrincipalFactory<AppUser> inner) : IUserClaimsPrincipalFactory<AppUser>
{
    public async Task<ClaimsPrincipal> CreateAsync(AppUser user)
    {
        var principal = await inner.CreateAsync(user);
        if (principal.Identity is ClaimsIdentity identity && !identity.HasClaim(c => c.Type == ClaimTypes.NameIdentifier))
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id));
        return principal;
    }

    /// <summary>Enveloppe la fabrique enregistrée en dernier (celle de Duende) dans ce décorateur.</summary>
    public static void Decorate(IServiceCollection services)
    {
        var registered = services.Last(d => d.ServiceType == typeof(IUserClaimsPrincipalFactory<AppUser>));
        services.Remove(registered);
        services.Add(new ServiceDescriptor(typeof(IUserClaimsPrincipalFactory<AppUser>), sp =>
        {
            var inner = registered.ImplementationFactory?.Invoke(sp)
                        ?? registered.ImplementationInstance
                        ?? ActivatorUtilities.CreateInstance(sp, registered.ImplementationType!);
            return new NameIdentifierClaimsFactory((IUserClaimsPrincipalFactory<AppUser>)inner);
        }, registered.Lifetime));
    }
}
