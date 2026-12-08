using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using sleeptracker.Data;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Payments;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Payments;

public sealed class PaymentServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly Gateway gateway = new();
    private readonly FailingSave failure = new();
    private readonly PaymentService service;
    private static readonly CheckoutReturnUrls Urls = new("https://localhost/Credits?payment=returned", "https://localhost/Credits?payment=canceled");
    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);

    public PaymentServiceTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).AddInterceptors(failure).Options);
        db.Database.EnsureCreated();
        db.Users.Add(new AppUser { Id = "alice", Timezone = "America/Toronto", TargetSleepHours = 8,
            Goal = "Test", DateOfBirth = new(2000, 1, 1) });
        db.CreditTransactions.Add(new CreditTransaction { UserId = "alice", Type = CreditTransactionType.FreeGrant,
            Amount = 10, Balance = 10, ReferenceId = "registration", CreatedAt = Now.AddDays(-1) });
        db.SaveChanges();
        service = new PaymentService(db, gateway, new Clock());
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
    private sealed class Clock : TimeProvider
    { public override DateTimeOffset GetUtcNow() => new(Now); }
    private sealed class Gateway : IStripeCheckoutGateway
    {
        public CreditPackageDto? Requested { get; private set; }
        public string? Country { get; private set; }
        public StripeCheckoutEvent? Event { get; set; } = Paid;
        public Task<CheckoutDto> CreateAsync(CreditPackageDto package, CheckoutReturnUrls returnUrls, string? country, CancellationToken cancellationToken = default)
        {
            Requested = package;
            Country = country;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new CheckoutDto("cs_test_checkout", "https://checkout.stripe.com/test"));
        }
        public StripeCheckoutEvent? Verify(string payload, string signature) => Event;
    }
    private sealed class FailingSave : SaveChangesInterceptor
    {
        public bool Fail { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Fail) throw new DbUpdateException("Échec simulé du crédit après changement du statut.");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
    private static StripeCheckoutEvent Paid => new("checkout.session.completed", "cs_test_checkout", "paid", "payment", "usd", 1000, false);
    private async Task CreateAsync()
    {
        var package = await db.CreditPackages.SingleAsync(p => p.IsActive);
        Assert.NotNull(await service.CreateCheckoutAsync("alice", package.Id, Urls));
    }
    private Task<WebhookResult> DeliverAsync() => service.HandleWebhookAsync("payload", "signature");

    [Fact]
    public async Task Checkout_transmet_le_pays_du_fuseau_horaire_du_profil()
    {
        var user = await db.Users.SingleAsync(u => u.Id == "alice");
        user.Timezone = "Europe/Paris";
        await db.SaveChangesAsync();
        await CreateAsync();
        Assert.Equal("FR", gateway.Country);
    }

    [Fact]
    public async Task Checkout_utilise_le_forfait_et_ne_credite_pas()
    {
        await CreateAsync();
        Assert.Equal((30, 10m), (gateway.Requested!.Credits, gateway.Requested.PriceUsd));
        Assert.Equal("CA", gateway.Country);
        var order = await db.Orders.SingleAsync();
        Assert.Equal((OrderStatus.Pending, 30, 10m, "alice"), (order.Status, order.CreditsGranted, order.AmountUsd, order.UserId));
        Assert.Single(await db.CreditTransactions.ToListAsync());
    }

    [Fact]
    public async Task Forfait_retire_et_utilisateur_inconnu_ne_creent_pas_de_session()
    {
        var package = await db.CreditPackages.SingleAsync(p => p.IsActive);
        Assert.Null(await service.CreateCheckoutAsync("absent", package.Id, Urls));
        Assert.Null(await service.CreateCheckoutAsync("alice", -1, Urls));
        package.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null(await service.CreateCheckoutAsync("alice", package.Id, Urls));
        Assert.Null(gateway.Requested);
        Assert.Empty(await db.Orders.ToListAsync());
    }

    [Fact]
    public async Task Webhook_rejoue_et_evenement_distinct_de_meme_session_creditent_une_seule_fois()
    {
        await CreateAsync();
        // Le forfait peut changer après la vente : la commande conserve ce qui a été acheté.
        var package = await db.CreditPackages.SingleAsync(p => p.IsActive);
        package.Credits = 60;
        package.PriceUsd = 20;
        await db.SaveChangesAsync();
        Assert.Equal(WebhookResult.Processed, await DeliverAsync());
        Assert.Equal(WebhookResult.Ignored, await DeliverAsync());
        gateway.Event = Paid with { Type = "checkout.session.async_payment_succeeded" };
        Assert.Equal(WebhookResult.Ignored, await DeliverAsync());
        var purchase = await db.CreditTransactions.SingleAsync(t => t.Type == CreditTransactionType.Purchase);
        Assert.Equal((30, 40, "cs_test_checkout"), (purchase.Amount, purchase.Balance, purchase.ReferenceId));
        Assert.Equal(OrderStatus.Completed, (await db.Orders.SingleAsync()).Status);
    }

    [Theory]
    [InlineData("unpaid")]
    [InlineData("no_payment_required")]
    public async Task Session_non_payee_ne_credite_rien(string status)
    {
        await CreateAsync();
        gateway.Event = Paid with { PaymentStatus = status };
        Assert.Equal(WebhookResult.Ignored, await DeliverAsync());
        Assert.Single(await db.CreditTransactions.ToListAsync());
        Assert.Equal(OrderStatus.Pending, (await db.Orders.SingleAsync()).Status);
    }

    [Theory]
    [InlineData("cad", 1000, "payment", false)]
    [InlineData("usd", 999, "payment", false)]
    [InlineData("usd", 1000, "subscription", false)]
    [InlineData("usd", 1000, "payment", true)]
    public async Task Paiement_incoherent_refuse(string currency, long amount, string mode, bool live)
    {
        await CreateAsync();
        gateway.Event = Paid with { Currency = currency, AmountTotal = amount, Mode = mode, Livemode = live };
        Assert.Equal(WebhookResult.InvalidPayment, await DeliverAsync());
        Assert.Single(await db.CreditTransactions.ToListAsync());
        Assert.Equal(OrderStatus.Pending, (await db.Orders.SingleAsync()).Status);
    }

    [Fact]
    public async Task Expiration_annule_la_commande_sans_credit()
    {
        await CreateAsync();
        gateway.Event = Paid with { Type = "checkout.session.expired", PaymentStatus = "unpaid" };
        Assert.Equal(WebhookResult.Processed, await DeliverAsync());
        Assert.Equal(WebhookResult.Ignored, await DeliverAsync());
        Assert.Equal(OrderStatus.Canceled, (await db.Orders.SingleAsync()).Status);
        Assert.Single(await db.CreditTransactions.ToListAsync());
    }

    [Fact]
    public async Task Signature_invalide_et_commande_inconnue_ne_creent_rien()
    {
        gateway.Event = null;
        Assert.Equal(WebhookResult.InvalidSignature, await DeliverAsync());
        gateway.Event = Paid;
        Assert.Equal(WebhookResult.UnknownOrder, await DeliverAsync());
        Assert.Single(await db.CreditTransactions.ToListAsync());
        Assert.Empty(await db.Orders.ToListAsync());
    }

    [Fact]
    public async Task Echec_du_credit_annule_le_statut_et_permet_une_relivraison()
    {
        await CreateAsync();
        failure.Fail = true;
        await Assert.ThrowsAsync<DbUpdateException>(DeliverAsync);
        Assert.Equal(OrderStatus.Pending, (await db.Orders.AsNoTracking().SingleAsync()).Status);
        Assert.Single(await db.CreditTransactions.ToListAsync());
        failure.Fail = false;
        Assert.Equal(WebhookResult.Processed, await DeliverAsync());
        Assert.Equal(40, (await db.CreditTransactions.SingleAsync(t => t.Type == CreditTransactionType.Purchase)).Balance);
    }

    [Fact]
    public async Task Compte_supprime_ne_recoit_pas_de_credit()
    {
        await CreateAsync();
        db.Users.Remove(await db.Users.SingleAsync());
        await db.SaveChangesAsync();
        Assert.Equal(WebhookResult.Ignored, await DeliverAsync());
        Assert.DoesNotContain(await db.CreditTransactions.ToListAsync(), t => t.Type == CreditTransactionType.Purchase);
    }

    [Fact]
    public async Task Annulation_du_webhook_ne_modifie_pas_la_commande()
    {
        await CreateAsync();
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.HandleWebhookAsync("", "", source.Token));
        Assert.Equal(OrderStatus.Pending, (await db.Orders.SingleAsync()).Status);
    }
}
