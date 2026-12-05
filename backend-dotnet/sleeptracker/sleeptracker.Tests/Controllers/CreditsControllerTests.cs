// Crédits (issue #86) : /Credits renvoie vers l'écran React en ne gardant que les retours Stripe connus, Checkout MVC
// en échec y revient avec son message, et l'API indique si l'achat est possible (mêmes règles que l'ancienne page).
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Controllers;
using sleeptracker.Controllers.Api;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using sleeptracker.Services;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Payments;
using sleeptracker.Tests.Reports;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Controllers;

public sealed class CreditsControllerTests
{
    private const string ReactCredits = "http://localhost:5173/app/credits";

    private static DefaultHttpContext Context(bool authenticated = true)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost:7073");
        if (authenticated) context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "alice")], "test"));
        return context;
    }
    private static void Prepare(Controller controller, bool authenticated = true, string? error = null)
    {
        var context = Context(authenticated);
        controller.ControllerContext = new ControllerContext { HttpContext = context };
        controller.TempData = new TempDataDictionary(context, new TempProvider(error));
    }
    private static void Prepare(ControllerBase controller)
    {
        controller.ControllerContext = new ControllerContext { HttpContext = Context() };
    }
    private sealed class TempProvider(string? error) : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) =>
            error is null ? new Dictionary<string, object>() : new Dictionary<string, object> { [CreditsController.ErrorKey] = error };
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
    private static IOptions<IdentityServerSettings> React => Options.Create(new IdentityServerSettings());

    private static CreditsApiController Api(StripeOptions stripe, TestHostEnvironment environment, ICreditService? credits = null,
        IPaymentService? payments = null)
    {
        var controller = new CreditsApiController(credits ?? new Credits(), payments ?? new Payments(false), Options.Create(stripe),
            React, environment, NullLogger<CreditsApiController>.Instance, ReportServiceTests.Localizer());
        Prepare(controller);
        return controller;
    }

    // ---------- /Credits (MVC) : redirection vers l'écran React ----------

    [Theory]
    [InlineData("returned", ReactCredits + "?payment=returned")]
    [InlineData("canceled", ReactCredits + "?payment=canceled")]
    [InlineData("success", ReactCredits)]
    [InlineData("<script>test</script>", ReactCredits)]
    [InlineData(null, ReactCredits)]
    public void Retour_Stripe_redirige_vers_React_en_filtrant_le_message(string? payment, string expected)
    {
        var controller = new CreditsController(React);
        Prepare(controller);
        Assert.Equal(expected, Assert.IsType<RedirectResult>(controller.Index(payment)).Url);
    }

    [Theory]
    [InlineData("unavailable", ReactCredits + "?checkout=unavailable")]
    [InlineData("package", ReactCredits + "?checkout=package")]
    [InlineData("autre", ReactCredits)]
    public void Echec_du_Checkout_MVC_transmis_a_React(string error, string expected)
    {
        var controller = new CreditsController(React);
        Prepare(controller, error: error);
        Assert.Equal(expected, Assert.IsType<RedirectResult>(controller.Index(null)).Url);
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

    // ---------- /api/credits : solde de l'utilisateur connecté et disponibilité de l'achat ----------

    [Fact]
    public async Task Solde_lu_pour_l_utilisateur_connecte_et_achat_disponible()
    {
        var credits = new Credits();
        var overview = await Api(Ready, TestHostEnvironment.Development, credits).Get();
        Assert.Equal("alice", credits.UserId);
        Assert.Equal(10, overview.Balance);
        Assert.True(overview.CheckoutAvailable);
    }

    [Fact]
    public async Task Configuration_incomplete_desactive_achat_et_conserve_solde()
    {
        var overview = await Api(new StripeOptions(), TestHostEnvironment.Development).Get();
        Assert.False(overview.CheckoutAvailable);
        Assert.Equal(10, overview.Balance);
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
        Assert.Equal(expected, (await Api(options, TestHostEnvironment.Production).Get()).CheckoutAvailable);
    }

    [Theory]
    [InlineData("localhost:5175", true)]
    [InlineData("192.168.1.20:5175", false)]
    public async Task En_developpement_achat_disponible_seulement_si_le_retour_est_valide(string host, bool expected)
    {
        var controller = Api(Ready, TestHostEnvironment.Development);
        controller.HttpContext.Request.Scheme = "http";
        controller.HttpContext.Request.Host = new HostString(host);
        Assert.Equal(expected, (await controller.Get()).CheckoutAvailable);
    }

    [Fact]
    public async Task Checkout_revient_sur_l_ecran_React_des_credits()
    {
        var payments = new Payments(false) { Url = "https://checkout.stripe.test/session" };
        var result = await Api(Ready, TestHostEnvironment.Development, payments: payments)
            .CreateCheckout(new CreateCreditCheckoutRequest(1));
        Assert.Equal("https://checkout.stripe.test/session", Assert.IsType<CreditCheckoutApiDto>(Assert.IsType<OkObjectResult>(result.Result).Value).Url);
        Assert.Equal(new CheckoutReturnUrls(ReactCredits + "?payment=returned", ReactCredits + "?payment=canceled"), payments.ReturnUrls);
    }

    private sealed class Payments(bool configurationError) : IPaymentService
    {
        public string? Url { get; init; }
        public CheckoutReturnUrls? ReturnUrls { get; private set; }
        public Task<CheckoutDto?> CreateCheckoutAsync(string userId, int packageId, CheckoutReturnUrls returnUrls, CancellationToken cancellationToken = default)
        {
            Assert.Equal("alice", userId);
            ReturnUrls = returnUrls;
            if (configurationError) throw new PaymentConfigurationException();
            return Task.FromResult(Url is null ? null : new CheckoutDto("cs_test", Url));
        }
        public Task<WebhookResult> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
