using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.Services.Identity;
namespace sleeptracker.Controllers.Api;

// Ouvert aussi aux comptes administratifs purs : le client React y choisit l'espace (usager ou administration)
[Route("api/account/access")]
[Authorize(Policy = ApiAuth.AccountPolicy)]
public sealed class AccountAccessController(IAccountAccessService access, IStringLocalizer<SharedResource> localizer) : ApiControllerCore(localizer)
{
    [HttpGet]
    public Task<AccountAccessDto> Get(CancellationToken ct) => access.GetAsync(UserId, ct);
}
