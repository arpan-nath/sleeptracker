using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Controllers;
using sleeptracker.DTOs.Payments;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Payments;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Payments;

public sealed class PaymentsControllerTests
{
    [Theory]
    [InlineData(WebhookResult.Processed, 200)]
    [InlineData(WebhookResult.Ignored, 200)]
    [InlineData(WebhookResult.InvalidSignature, 400)]
    [InlineData(WebhookResult.InvalidPayment, 400)]
    [InlineData(WebhookResult.UnknownOrder, 503)]
    public async Task Webhook_transmet_le_corps_brut_et_acquitte_seulement_les_resultats_traitables(WebhookResult result, int status)
    {
        const string payload = "{ \"id\": \"evt_test\" }\n";
        var service = new RecordingService(result);
        var context = new DefaultHttpContext();
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(payload));
        context.Request.Headers["Stripe-Signature"] = "signature-originale";
        using var source = new CancellationTokenSource();
        var controller = new PaymentsController(service, Options.Create(new StripeOptions()), TestHostEnvironment.Development,
            NullLogger<PaymentsController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };

        var response = Assert.IsAssignableFrom<StatusCodeResult>(await controller.Webhook(source.Token));

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(payload, service.Payload);
        Assert.Equal("signature-originale", service.Signature);
        Assert.Equal(source.Token, service.Token);
    }

    [Theory]
    [InlineData("http", "localhost:5175", "", "", "http://localhost:5175/Credits")]
    [InlineData("https", "localhost:7073", "/app", "", "https://localhost:7073/app/Credits")]
    [InlineData("http", "sleeptracker:8080", "", "https://sleeptrack.example/", "https://sleeptrack.example/Credits")]
    [InlineData("http", "sleeptracker:8080", "", " https://sleeptrack.example/ ", "https://sleeptrack.example/Credits")]
    [InlineData("http", "localhost:5175", "", null, "http://localhost:5175/Credits")]
    public async Task Checkout_revient_sur_l_adresse_publique_ou_celle_du_navigateur_en_developpement(
        string scheme, string host, string pathBase, string? publicBaseUrl, string expected)
    {
        var service = new RecordingService(WebhookResult.Processed);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")], "Test"))
        };
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString(host);
        context.Request.PathBase = pathBase;
        var controller = new PaymentsController(service, Options.Create(new StripeOptions { PublicBaseUrl = publicBaseUrl }),
            TestHostEnvironment.Development, NullLogger<PaymentsController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };

        var redirect = Assert.IsType<RedirectResult>(await controller.Checkout(1, default));

        Assert.Equal("https://checkout.stripe.com/test", redirect.Url);
        Assert.Equal(new CheckoutReturnUrls($"{expected}?payment=returned", $"{expected}?payment=canceled"), service.ReturnUrls);
    }

    [Fact]
    public async Task Hors_developpement_sans_adresse_publique_ne_cree_pas_de_session()
    {
        var service = new RecordingService(WebhookResult.Processed);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")], "Test"))
        };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("attaquant.example");
        var controller = new PaymentsController(service, Options.Create(new StripeOptions()),
            TestHostEnvironment.Production, NullLogger<PaymentsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(context, new NoTempData())
        };

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Checkout(1, default));

        Assert.Equal("Credits", redirect.ControllerName);
        Assert.Equal("unavailable", controller.TempData[CreditsController.ErrorKey]);
        Assert.Null(service.ReturnUrls);
    }

    private sealed class NoTempData : Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed class RecordingService(WebhookResult result) : IPaymentService
    {
        public string? Payload { get; private set; }
        public string? Signature { get; private set; }
        public CancellationToken Token { get; private set; }
        public CheckoutReturnUrls? ReturnUrls { get; private set; }
        public Task<CheckoutDto?> CreateCheckoutAsync(string userId, int packageId, CheckoutReturnUrls returnUrls, CancellationToken cancellationToken = default)
        {
            ReturnUrls = returnUrls;
            return Task.FromResult<CheckoutDto?>(new("cs_test_checkout", "https://checkout.stripe.com/test"));
        }
        public Task<WebhookResult> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken = default)
        {
            Payload = payload;
            Signature = signature;
            Token = cancellationToken;
            return Task.FromResult(result);
        }
    }
}
