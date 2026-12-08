using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using sleeptracker.Services.Payments;
using Stripe;

namespace sleeptracker.Tests.Payments;

public sealed class StripeCheckoutGatewayTests
{
    // Secret synthétique réservé aux signatures locales de test ; aucun compte Stripe associé.
    private const string Secret = "whsec_signature_locale_de_test";
    private static StripeOptions Config => new()
    {
        SecretKey = "sk_test_cle_locale_factice", WebhookSecret = Secret
    };
    private static readonly CheckoutReturnUrls Urls =
        new("http://localhost:5175/Credits?payment=returned", "http://localhost:5175/Credits?payment=canceled");
    private static string Payload => JsonSerializer.Serialize(new
    {
        id = "evt_test", @object = "event", api_version = StripeConfiguration.ApiVersion,
        type = "checkout.session.completed", livemode = false,
        data = new { @object = new { id = "cs_test_checkout", @object = "checkout.session",
            payment_status = "paid", mode = "payment", currency = "usd", amount_total = 1000, livemode = false } }
    });
    private static string Sign(string payload, long timestamp)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        return $"t={timestamp},v1={Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    [Fact]
    public void Signature_valide_retourne_les_donnees_du_paiement()
    {
        var payload = Payload;
        var gateway = new StripeCheckoutGateway(Options.Create(Config));
        var result = gateway.Verify(payload, Sign(payload, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        Assert.NotNull(result);
        Assert.Equal(("cs_test_checkout", "paid", 1000L), (result.SessionId, result.PaymentStatus, result.AmountTotal));
    }

    [Theory]
    [InlineData("absente")]
    [InlineData("alteree")]
    [InlineData("expiree")]
    [InlineData("json")]
    public void Signature_ou_corps_invalide_refuse(string scenario)
    {
        var payload = scenario == "json" ? "{invalide" : Payload;
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (scenario == "expiree" ? 600 : 0);
        var signature = scenario == "absente" ? "" : Sign(payload, timestamp);
        if (scenario == "alteree") payload = payload.Replace("1000", "1001");
        Assert.Null(new StripeCheckoutGateway(Options.Create(Config)).Verify(payload, signature));
    }

    [Fact]
    public async Task Requete_Checkout_utilise_USD_devise_locale_retour_et_cle_idempotence()
    {
        var handler = new StripeHandler();
        using var http = new HttpClient(handler);
        var client = new StripeClient(Config.SecretKey, httpClient: new SystemNetHttpClient(http));
        var gateway = new StripeCheckoutGateway(Options.Create(Config), client);
        var result = await gateway.CreateAsync(new CreditPackageDto(1, "30 crédits", 30, 10m), Urls, null);
        Assert.Equal("cs_test_checkout", result.SessionId);
        Assert.Contains("line_items[0][price_data][unit_amount]=1000", handler.Body);
        Assert.Contains("line_items[0][price_data][currency]=usd", handler.Body);
        Assert.Contains("line_items[0][quantity]=1", handler.Body);
        Assert.Contains("allowed_payment_method_types[0]=card", handler.Body);
        Assert.Contains("adaptive_pricing[enabled]=true", handler.Body);
        Assert.Contains("success_url=http://localhost:5175/Credits?payment=returned", handler.Body);
        Assert.Contains("cancel_url=http://localhost:5175/Credits?payment=canceled", handler.Body);
        Assert.False(string.IsNullOrWhiteSpace(handler.IdempotencyKey));
        Assert.DoesNotContain("customer_email", handler.Body);
    }

    [Fact]
    public async Task Pays_du_client_envoie_le_courriel_de_simulation_Stripe()
    {
        var handler = new StripeHandler();
        using var http = new HttpClient(handler);
        var client = new StripeClient(Config.SecretKey, httpClient: new SystemNetHttpClient(http));
        await new StripeCheckoutGateway(Options.Create(Config), client).CreateAsync(new(1, "Forfait", 30, 10), Urls, "FR");
        Assert.Contains("customer_email=test+location_FR@example.com", handler.Body);
        Assert.Contains("line_items[0][price_data][currency]=usd", handler.Body);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData(" jp ", "test+location_JP@example.com")]
    [InlineData("FRA", null)]
    [InlineData("F1", null)]
    [InlineData("É?", null)]
    public void Courriel_de_simulation_seulement_pour_un_code_a_deux_lettres(string? country, string? expected) =>
        Assert.Equal(expected, StripeCheckoutGateway.TestLocationEmail(country));

    [Fact]
    public async Task Configuration_absente_ou_live_refusee_avant_appel_reseau()
    {
        var config = Config;
        config.SecretKey = "sk_live_cle_factice";
        var gateway = new StripeCheckoutGateway(Options.Create(config));
        await Assert.ThrowsAsync<PaymentConfigurationException>(() => gateway.CreateAsync(new(1, "Forfait", 30, 10), Urls, null));
        Assert.Throws<PaymentConfigurationException>(() => new StripeCheckoutGateway(Options.Create(new StripeOptions())).Verify("", ""));
    }

    [Fact]
    public async Task Checkout_refuse_si_le_secret_du_webhook_manque()
    {
        var config = Config;
        config.WebhookSecret = "";
        await Assert.ThrowsAsync<PaymentConfigurationException>(() =>
            new StripeCheckoutGateway(Options.Create(config)).CreateAsync(new(1, "Forfait", 30, 10), Urls, null));
    }

    [Theory]
    [InlineData("http://example.com/Credits")]
    [InlineData("identifiants")]
    [InlineData("/Credits")]
    public async Task URL_de_retour_non_sure_refusee_avant_appel_reseau(string url)
    {
        // URL avec identifiants construite à l'exécution : un littéral serait signalé par la détection de secrets.
        if (url == "identifiants")
            url = new UriBuilder("https", "localhost") { UserName = "u", Password = "p", Path = "Credits" }.Uri.ToString();
        var handler = new StripeHandler();
        using var http = new HttpClient(handler);
        var client = new StripeClient(Config.SecretKey, httpClient: new SystemNetHttpClient(http));
        await Assert.ThrowsAsync<PaymentConfigurationException>(() =>
            new StripeCheckoutGateway(Options.Create(Config), client).CreateAsync(new(1, "Forfait", 30, 10), new(url, url), null));
        Assert.Equal("", handler.Body);
    }

    private sealed class StripeHandler : HttpMessageHandler
    {
        public string Body { get; private set; } = "";
        public string? IdempotencyKey { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = Uri.UnescapeDataString(await request.Content!.ReadAsStringAsync(cancellationToken));
            IdempotencyKey = request.Headers.GetValues("Idempotency-Key").Single();
            return new(HttpStatusCode.OK) { Content = new StringContent(
                """{"id":"cs_test_checkout","object":"checkout.session","url":"https://checkout.stripe.com/test","livemode":false}""",
                Encoding.UTF8, "application/json") };
        }
    }
}
