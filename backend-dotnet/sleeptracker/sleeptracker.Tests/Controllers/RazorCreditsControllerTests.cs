using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Controllers;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using sleeptracker.Models.ViewModels.Credits;
using sleeptracker.Services;
using sleeptracker.Services.Payments;
using sleeptracker.Tests.Payments;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Controllers;

public sealed class RazorCreditsControllerTests
{
    private static DefaultHttpContext Context(bool authenticated = true)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost:7073");
        if (authenticated) context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "alice")], "test"));
        return context;
    }
    private static void Prepare(Controller controller, bool authenticated = true)
    {
        var context = Context(authenticated);
        controller.ControllerContext = new ControllerContext { HttpContext = context };
        controller.TempData = new TempDataDictionary(context, new TempProvider());
    }
    private sealed class TempProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
    private sealed class Credits : ICreditService
    {
        public string? UserId { get; private set; }
        public Task<CreditOverviewDto> GetAsync(string userId, CancellationToken cancellationToken = default)
        {
            UserId = userId;
            return Task.FromResult(new CreditOverviewDto(10, [], [new(1, "30 crédits", 30, 10)]));
        }
        public Task<IReadOnlyList<CreditPackageDto>> GetActivePackagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CreditPackageDto>>([new(1, "30 crédits", 30, 10)]);
    }
    private static StripeOptions Ready => new() { SecretKey = "sk_test_factice", WebhookSecret = "whsec_factice" };

    [Theory]
    [InlineData("returned", "returned")]
    [InlineData("canceled", "canceled")]
    [InlineData("success", null)]
    [InlineData("<script>test</script>", null)]
    public async Task Retour_Stripe_ne_modifie_pas_le_solde_et_filtre_le_message(string payment, string? notice)
    {
        var credits = new Credits();
        var controller = new CreditsController(credits, new StubLocalPricing(), Options.Create(Ready), TestHostEnvironment.Development);
        Prepare(controller);
        var view = Assert.IsType<ViewResult>(await controller.Index(payment));
        var model = Assert.IsType<CreditsViewModel>(view.Model);
        Assert.Equal("alice", credits.UserId);
        Assert.Equal(10, model.Overview.Balance);
        Assert.Equal(notice, model.Notice);
        Assert.True(model.CheckoutAvailable);
    }

    [Fact]
    public async Task Configuration_incomplete_desactive_achat_et_conserve_solde()
    {
        var controller = new CreditsController(new Credits(), new StubLocalPricing(), Options.Create(new StripeOptions()), TestHostEnvironment.Development);
        Prepare(controller);
        var model = Assert.IsType<CreditsViewModel>(Assert.IsType<ViewResult>(await controller.Index(null)).Model);
        Assert.False(model.CheckoutAvailable);
        Assert.Equal(10, model.Overview.Balance);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("http://sleeptrack.example", false)]
    [InlineData("https://sleeptrack.example?x=1", false)]
    [InlineData("https://localhost:7073", false)]
    [InlineData("http://localhost:5175", false)]
    [InlineData("https://sleeptrack.example/", true)]
    public async Task Hors_developpement_achat_exige_une_adresse_publique_https(string publicBaseUrl, bool expected)
    {
        var options = Ready;
        options.PublicBaseUrl = publicBaseUrl;
        var controller = new CreditsController(new Credits(), new StubLocalPricing(), Options.Create(options), TestHostEnvironment.Production);
        Prepare(controller);
        var model = Assert.IsType<CreditsViewModel>(Assert.IsType<ViewResult>(await controller.Index(null)).Model);
        Assert.Equal(expected, model.CheckoutAvailable);
    }

    [Theory]
    [InlineData("localhost:5175", true)]
    [InlineData("192.168.1.20:5175", false)]
    public async Task En_developpement_achat_disponible_seulement_si_le_retour_est_valide(string host, bool expected)
    {
        var controller = new CreditsController(new Credits(), new StubLocalPricing(), Options.Create(Ready), TestHostEnvironment.Development);
        Prepare(controller);
        controller.HttpContext.Request.Scheme = "http";
        controller.HttpContext.Request.Host = new HostString(host);
        var model = Assert.IsType<CreditsViewModel>(Assert.IsType<ViewResult>(await controller.Index(null)).Model);
        Assert.Equal(expected, model.CheckoutAvailable);
    }

    [Fact]
    public async Task Identite_absente_refuse_la_lecture()
    {
        var credits = new Credits();
        var controller = new CreditsController(credits, new StubLocalPricing(), Options.Create(Ready), TestHostEnvironment.Development);
        Prepare(controller, false);
        Assert.IsType<UnauthorizedResult>(await controller.Index(null));
        Assert.Null(credits.UserId);
    }

    [Theory]
    [InlineData(false, "package")]
    [InlineData(true, "unavailable")]
    public async Task Checkout_en_echec_revient_sur_la_page_avec_message(bool configurationError, string expected)
    {
        var controller = new PaymentsController(new Payments(configurationError), Options.Create(Ready), TestHostEnvironment.Development,
            NullLogger<PaymentsController>.Instance);
        Prepare(controller);
        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Checkout(1, default));
        Assert.Equal("Credits", redirect.ControllerName);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal(expected, controller.TempData[CreditsController.ErrorKey]);
    }
    private sealed class Payments(bool configurationError) : IPaymentService
    {
        public Task<CheckoutDto?> CreateCheckoutAsync(string userId, int packageId, CheckoutReturnUrls returnUrls, CancellationToken cancellationToken = default)
        {
            Assert.Equal("alice", userId);
            if (configurationError) throw new PaymentConfigurationException();
            return Task.FromResult<CheckoutDto?>(null);
        }
        public Task<WebhookResult> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
