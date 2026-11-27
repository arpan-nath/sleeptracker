using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using Stripe;
using Stripe.Checkout;

namespace sleeptracker.Services.Payments;

public sealed class StripeCheckoutGateway(IOptions<StripeOptions> options, IStripeClient? client = null) : IStripeCheckoutGateway
{
    public async Task<CheckoutDto> CreateAsync(CreditPackageDto package, CancellationToken cancellationToken = default)
    {
        var config = options.Value;
        config.ValidateCheckout();
        config.ValidateWebhook();
        var sessions = new SessionService(client ?? new StripeClient(config.SecretKey));
        var session = await sessions.CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            AllowedPaymentMethodTypes = ["card"],
            AdaptivePricing = new SessionAdaptivePricingOptions { Enabled = false },
            SuccessUrl = config.SuccessUrl,
            CancelUrl = config.CancelUrl,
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
