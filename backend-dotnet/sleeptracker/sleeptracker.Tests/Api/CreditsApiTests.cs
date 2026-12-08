// Achat de crédits depuis le client React (POST /api/credits/checkout), par le vrai pipeline HTTP : liaison du corps
// JSON, validation, configuration Stripe et URL de retour. Stripe est remplacé par une passerelle factice.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using sleeptracker.Enums;
using sleeptracker.Services.Payments;

namespace sleeptracker.Tests.Api;

public sealed class CreditsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/credits/checkout";

    [Fact]
    public async Task Achat_react_ouvre_checkout_avec_retour_sur_la_page_credits_react()
    {
        var gateway = new FakeGateway();
        using var configured = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Stripe:SecretKey", "sk_test_configuration_locale");
            builder.UseSetting("Stripe:PublicBaseUrl", "https://sleeptrack.test");
            builder.ConfigureTestServices(services => services.AddScoped<IStripeCheckoutGateway>(_ => gateway));
        });
        using var client = configured.CreateClient();
        client.DefaultRequestHeaders.Add(ApiFactory.UserHeader, ApiFactory.UserA);
        await using var db = factory.NewDb();
        var package = await db.CreditPackages.AsNoTracking().FirstAsync(p => p.IsActive);

        var overview = await client.GetFromJsonAsync<JsonElement>("/api/credits");
        Assert.True(overview.GetProperty("checkoutAvailable").GetBoolean());

        var response = await client.PostAsJsonAsync(Url, new { packageId = package.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var checkout = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(FakeGateway.CheckoutUrl, checkout.GetProperty("url").GetString());
        Assert.Equal("http://localhost:5173/app/credits?payment=returned", gateway.ReturnUrls?.SuccessUrl);
        Assert.Equal("http://localhost:5173/app/credits?payment=canceled", gateway.ReturnUrls?.CancelUrl);
        var order = await db.Orders.AsNoTracking().SingleAsync(o => o.StripeSessionId == FakeGateway.SessionId);
        Assert.Equal(ApiFactory.UserA, order.UserId);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(package.Credits, order.CreditsGranted);
    }

    [Fact]
    public async Task Achat_react_sans_configuration_stripe_repond_503_et_non_500()
    {
        // Clé vide imposée : une configuration Stripe héritée de l'environnement ne doit pas fausser le test.
        var gateway = new FakeGateway();
        using var unconfigured = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Stripe:SecretKey", "");
            builder.ConfigureTestServices(services => services.AddScoped<IStripeCheckoutGateway>(_ => gateway));
        });
        using var client = unconfigured.CreateClient();
        client.DefaultRequestHeaders.Add(ApiFactory.UserHeader, ApiFactory.UserA);
        await using var db = factory.NewDb();
        var package = await db.CreditPackages.AsNoTracking().FirstAsync(p => p.IsActive);

        var response = await client.PostAsJsonAsync(Url, new { packageId = package.Id });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Null(gateway.ReturnUrls);
    }

    [Theory]
    [InlineData("fr", "Cette offre n’est plus disponible. Choisissez une offre disponible ci-dessous.")]
    [InlineData("es", "Esta oferta ya no está disponible. Elige una de las ofertas disponibles abajo.")]
    public async Task Achat_react_refuse_un_forfait_invalide_avec_un_message_localise(string culture, string message)
    {
        using var client = factory.ClientFor(ApiFactory.UserA, culture);

        var response = await client.PostAsJsonAsync(Url, new { packageId = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var errors = problem.GetProperty("errors").EnumerateObject().Single();
        Assert.Equal("packageId", errors.Name, ignoreCase: true);
        Assert.Equal(message, errors.Value[0].GetString());
    }

    private sealed class FakeGateway : IStripeCheckoutGateway
    {
        public const string SessionId = "cs_test_achat_react";
        public const string CheckoutUrl = "https://checkout.stripe.com/c/pay/cs_test_achat_react";
        public CheckoutReturnUrls? ReturnUrls { get; private set; }

        public Task<CheckoutDto> CreateAsync(CreditPackageDto package, CheckoutReturnUrls returnUrls, string? country,
            CancellationToken cancellationToken = default)
        {
            ReturnUrls = returnUrls;
            return Task.FromResult(new CheckoutDto(SessionId, CheckoutUrl));
        }

        public StripeCheckoutEvent? Verify(string payload, string signature) => null;
    }
}
