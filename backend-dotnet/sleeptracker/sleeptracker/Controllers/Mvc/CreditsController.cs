using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
public sealed class CreditsController(IOptions<IdentityServerSettings> identityServer) : Controller
{
    public const string ErrorKey = "CreditsError";

    [HttpGet]
    public IActionResult Index(string? payment)
    {
        var reactOrigin = identityServer.Value.ReactOrigins.FirstOrDefault();
        var destination = Uri.TryCreate(reactOrigin, UriKind.Absolute, out var origin)
                          && (origin.Scheme == Uri.UriSchemeHttp || origin.Scheme == Uri.UriSchemeHttps)
            ? origin.GetLeftPart(UriPartial.Authority) + "/app/credits"
            : Url.Content("~/app/credits");

        var query = QueryString.Empty;
        if (payment is "returned" or "canceled") query = query.Add("payment", payment);
        if (TempData[ErrorKey] is string error && error is "unavailable" or "package")
            query = query.Add("checkout", error);
        return Redirect(destination + query.ToUriComponent());
    }
}
