using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using sleeptracker.Models.ViewModels.Credits;
using sleeptracker.Services;
using sleeptracker.Services.Payments;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
public sealed class CreditsController(ICreditService credits, ILocalPricing localPricing, IOptions<StripeOptions> stripe, IHostEnvironment environment) : Controller
{
    public const string ErrorKey = "CreditsError";

    [HttpGet]
    public async Task<IActionResult> Index(string? payment, CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var available = stripe.Value.ReturnBaseUrl(environment.IsDevelopment(), $"{Request.Scheme}://{Request.Host}{Request.PathBase}") is not null;
        try { stripe.Value.ValidateCheckout(); stripe.Value.ValidateWebhook(); }
        catch (PaymentConfigurationException) { available = false; }

        // Ces paramètres signalent seulement le retour du navigateur, jamais un paiement vérifié.
        var notice = TempData[ErrorKey] is string error && error is "unavailable" or "package"
            ? error : payment switch { "returned" => "returned", "canceled" => "canceled", _ => null };
        var overview = await credits.GetAsync(userId, cancellationToken);
        return View(new CreditsViewModel(overview, available, notice)
        {
            LocalPrice = await localPricing.ForUserAsync(userId, cancellationToken),
            ReferralUrl = overview.ReferralCode is { } code
                ? Url.Page("/Account/Register", pageHandler: null, values: new { area = "Identity", referral = code }, protocol: Request.Scheme)
                : null
        });
    }
}
