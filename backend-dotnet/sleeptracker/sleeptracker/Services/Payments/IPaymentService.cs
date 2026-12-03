using sleeptracker.DTOs.Payments;

namespace sleeptracker.Services.Payments;

public interface IPaymentService
{
    // Null si le forfait actif ou l'utilisateur n'existe plus. Aucun crédit accordé ici.
    Task<CheckoutDto?> CreateCheckoutAsync(string userId, int packageId, CheckoutReturnUrls returnUrls, CancellationToken cancellationToken = default);
    Task<WebhookResult> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken = default);
}
