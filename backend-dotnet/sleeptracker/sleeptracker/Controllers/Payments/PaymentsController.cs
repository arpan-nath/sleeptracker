using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Payments;
using sleeptracker.Services.Payments;

namespace sleeptracker.Controllers;

public sealed class PaymentsController(IPaymentService payments, IOptions<StripeOptions> stripe, IHostEnvironment environment,
    ILogger<PaymentsController> logger) : Controller
{
    [Authorize(Policy = "UserSpace")]
    [HttpPost("Credits/Checkout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(int packageId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        try
        {
            var checkout = await payments.CreateCheckoutAsync(userId, packageId, ReturnUrls(), cancellationToken);
            if (checkout is null)
            {
                TempData[CreditsController.ErrorKey] = "package";
                return RedirectToAction("Index", "Credits");
            }
            return Redirect(checkout.Url);
        }
        catch (PaymentConfigurationException)
        {
            TempData[CreditsController.ErrorKey] = "unavailable";
            return RedirectToAction("Index", "Credits");
        }
        catch (Stripe.StripeException)
        {
            logger.LogWarning("Création de session Checkout indisponible.");
            TempData[CreditsController.ErrorKey] = "unavailable";
            return RedirectToAction("Index", "Credits");
        }
    }

    // Retour sur Stripe:PublicBaseUrl ; en développement, sur l'adresse et le port utilisés par le navigateur.
    private CheckoutReturnUrls ReturnUrls()
    {
        var baseUrl = stripe.Value.ReturnBaseUrl(environment.IsDevelopment(), $"{Request.Scheme}://{Request.Host}{Request.PathBase}")
            ?? throw new PaymentConfigurationException();
        var credits = $"{baseUrl}/Credits";
        return new($"{credits}?payment=returned", $"{credits}?payment=canceled");
    }

    [AllowAnonymous]
    [HttpPost("payments/stripe/webhook")]
    [IgnoreAntiforgeryToken] // Authentification par signature Stripe, aucun cookie requis.
    [RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> Webhook(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(cancellationToken);
        try
        {
            var result = await payments.HandleWebhookAsync(payload, Request.Headers["Stripe-Signature"].ToString(), cancellationToken);
            return result switch
            {
                WebhookResult.InvalidSignature or WebhookResult.InvalidPayment => BadRequest(),
                WebhookResult.UnknownOrder => StatusCode(StatusCodes.Status503ServiceUnavailable),
                _ => Ok()
            };
        }
        catch (PaymentConfigurationException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        // Les erreurs de stockage ne sont pas acquittées : Stripe doit pouvoir réessayer.
    }
}
