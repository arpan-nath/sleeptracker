using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.Services.Identity;
namespace sleeptracker.Controllers.Api;

[Route("api/account/access")]
public sealed class AccountAccessController(IAccountAccessService access, IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    [HttpGet]
    public Task<AccountAccessDto> Get(CancellationToken ct) => access.GetAsync(UserId, ct);
}
