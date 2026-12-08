using System.Data;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Services.Payments;

public sealed class PaymentService(ApplicationDbContext db, IStripeCheckoutGateway stripe, TimeProvider time) : IPaymentService
{
    public async Task<CheckoutDto?> CreateCheckoutAsync(string userId, int packageId, CheckoutReturnUrls returnUrls, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId && u.Status == AccountStatus.Active)
            .Select(u => new { u.Timezone }).SingleOrDefaultAsync(cancellationToken);
        if (user is null) return null;
        var package = await db.CreditPackages.AsNoTracking()
            .Where(p => p.Id == packageId && p.IsActive)
            .Select(p => new CreditPackageDto(p.Id, p.Name, p.Credits, p.PriceUsd))
            .SingleOrDefaultAsync(cancellationToken);
        if (package is null) return null;
        if (package.PriceUsd <= 0 || package.Credits <= 0 || decimal.Round(package.PriceUsd, 2) != package.PriceUsd)
            throw new InvalidOperationException("Forfait payant invalide.");

        var checkout = await stripe.CreateAsync(package, returnUrls, TimeZoneRegions.CountryOf(user.Timezone), cancellationToken);
        db.Orders.Add(new Order
        {
            UserId = userId, CreditPackageId = package.Id, StripeSessionId = checkout.SessionId,
            AmountUsd = package.PriceUsd, CreditsGranted = package.Credits,
            Status = OrderStatus.Pending, CreatedAt = time.GetUtcNow().UtcDateTime
        });
        // Ne transmettre l'URL au client qu'après sauvegarde : le webhook retrouvera la commande.
        await db.SaveChangesAsync(cancellationToken);
        return checkout;
    }

    public async Task<WebhookResult> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var evt = stripe.Verify(payload, signature);
        if (evt is null) return WebhookResult.InvalidSignature;
        if (evt.Livemode) return WebhookResult.InvalidPayment;
        var paidEvent = evt.Type is "checkout.session.completed" or "checkout.session.async_payment_succeeded";
        var expired = evt.Type == "checkout.session.expired";
        if (!paidEvent && !expired) return WebhookResult.Ignored;
        if (string.IsNullOrWhiteSpace(evt.SessionId)) return WebhookResult.InvalidPayment;
        if (paidEvent && evt.PaymentStatus != "paid") return WebhookResult.Ignored;

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // Sérialisable : deux paiements distincts ne peuvent pas calculer leur solde à partir
            // du même état. Un conflit SQL laisse le webhook échouer pour permettre sa relivraison.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            try
            {
                var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.StripeSessionId == evt.SessionId, cancellationToken);
                if (order is null) return WebhookResult.UnknownOrder;
                if (order.Status != OrderStatus.Pending || order.UserId is null) return WebhookResult.Ignored;
                if (paidEvent && (evt.Mode != "payment" || evt.Currency != "usd"
                    || evt.AmountTotal != checked((long)(order.AmountUsd * 100m)) || order.CreditsGranted <= 0))
                    return WebhookResult.InvalidPayment;

                // Mise à jour conditionnelle et crédit dans la même transaction : une session = un achat.
                var updated = await db.Orders.Where(o => o.Id == order.Id && o.Status == OrderStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, expired ? OrderStatus.Canceled : OrderStatus.Completed), cancellationToken);
                if (updated == 0) return WebhookResult.Ignored;
                if (paidEvent)
                {
                    var balance = await db.CreditTransactions.Where(t => t.UserId == order.UserId)
                        .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
                        .Select(t => (int?)t.Balance).FirstOrDefaultAsync(cancellationToken) ?? 0;
                    db.CreditTransactions.Add(new CreditTransaction
                    {
                        UserId = order.UserId, Type = CreditTransactionType.Purchase,
                        Amount = order.CreditsGranted, Balance = checked(balance + order.CreditsGranted),
                        ReferenceId = order.StripeSessionId, CreatedAt = time.GetUtcNow().UtcDateTime
                    });
                    AuditTrail.Add(db, order.UserId, AuditAction.PurchaseCredits, AuditCategory.Credit,
                        new { OrderId = order.Id, Credits = order.CreditsGranted }, time.GetUtcNow().UtcDateTime);
                    await db.SaveChangesAsync(cancellationToken);
                }
                await transaction.CommitAsync(cancellationToken);
                return WebhookResult.Processed;
            }
            finally
            {
                // Une tentative annulée ne doit laisser aucun crédit suivi pour un nouvel essai.
                db.ChangeTracker.Clear();
            }
        });
    }
}
