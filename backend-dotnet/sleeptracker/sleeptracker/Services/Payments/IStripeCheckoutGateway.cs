using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;

namespace sleeptracker.Services.Payments;

// Adaptateur externe : seuls les événements dont la signature est vérifiée peuvent être retournés.
public sealed record StripeCheckoutEvent(string Type, string SessionId, string PaymentStatus,
    string Mode, string Currency, long? AmountTotal, bool Livemode);

public interface IStripeCheckoutGateway
{
    Task<CheckoutDto> CreateAsync(CreditPackageDto package, CheckoutReturnUrls returnUrls, CancellationToken cancellationToken = default);
    StripeCheckoutEvent? Verify(string payload, string signature);
}
