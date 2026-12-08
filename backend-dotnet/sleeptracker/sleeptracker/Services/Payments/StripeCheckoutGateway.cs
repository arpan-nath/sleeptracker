using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using Stripe;
using Stripe.Checkout;

namespace sleeptracker.Services.Payments;

public sealed class StripeCheckoutGateway(IOptions<StripeOptions> options, IStripeClient? client = null) : IStripeCheckoutGateway
{
    public async Task<CheckoutDto> CreateAsync(CreditPackageDto package, CheckoutReturnUrls returnUrls, string? country, CancellationToken cancellationToken = default)
    {
        var config = options.Value;
        config.ValidateCheckout();
        config.ValidateWebhook();
        if (!StripeOptions.IsValidReturnUrl(returnUrls.SuccessUrl) || !StripeOptions.IsValidReturnUrl(returnUrls.CancelUrl))
            throw new PaymentConfigurationException();
        var sessions = new SessionService(client ?? new StripeClient(config.SecretKey));
        var session = await sessions.CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            AllowedPaymentMethodTypes = ["card"],
            // Prix fixé en USD ; Stripe l'affiche et le facture dans la devise locale du client
            // (CAD, EUR…) selon sa localisation. La session et le webhook restent en USD.
            AdaptivePricing = new SessionAdaptivePricingOptions { Enabled = true },
            // Clé de test seulement (ValidateCheckout) : Stripe choisit la devise d'après ce courriel de simulation
            // de pays, et non d'après l'adresse IP. Le pays vient du fuseau horaire du profil.
            CustomerEmail = TestLocationEmail(country),
            SuccessUrl = returnUrls.SuccessUrl,
            CancelUrl = returnUrls.CancelUrl,
            LineItems = [new SessionLineItemOptions
            {
                Quantity = 1,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = "usd", UnitAmount = checked((long)(package.PriceUsd * 100m)),
                    ProductData = new SessionLineItemPriceDataProductDataOptions { Name = package.Name }
                }
            }]
        }, new RequestOptions { IdempotencyKey = Guid.NewGuid().ToString("N") }, cancellationToken);
        if (session.Livemode || string.IsNullOrWhiteSpace(session.Id) || string.IsNullOrWhiteSpace(session.Url))
            throw new InvalidOperationException("Session Checkout de test invalide.");
        return new(session.Id, session.Url);
    }

    // Courriel documenté par Stripe pour simuler un pays en mode test ; null si le code pays est invalide.
    public static string? TestLocationEmail(string? country)
    {
        var code = (country ?? "").Trim().ToUpperInvariant();
        return code.Length == 2 && code.All(char.IsAsciiLetterUpper) ? $"test+location_{code}@example.com" : null;
    }

    public StripeCheckoutEvent? Verify(string payload, string signature)
    {
        options.Value.ValidateWebhook();
        try
        {
            var evt = EventUtility.ConstructEvent(payload, signature, options.Value.WebhookSecret);
            if (evt.Data.Object is not Session session)
                return new(evt.Type, "", "", "", "", null, evt.Livemode);
            return new(evt.Type, session.Id, session.PaymentStatus, session.Mode, session.Currency,
                session.AmountTotal, evt.Livemode || session.Livemode);
        }
        catch (StripeException) { return null; }
        catch (Newtonsoft.Json.JsonException) { return null; }
        catch (System.Text.Json.JsonException) { return null; }
    }
}
