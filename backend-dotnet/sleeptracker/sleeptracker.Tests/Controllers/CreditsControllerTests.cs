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

namespace sleeptracker.Tests.Controllers;

public sealed class CreditsControllerTests
{
    private static DefaultHttpContext Context(bool authenticated = true)
    {
        var context = new DefaultHttpContext();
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
    private static StripeOptions Ready => new() { SecretKey = "sk_test_factice", WebhookSecret = "whsec_factice",
        SuccessUrl = "https://localhost/Credits", CancelUrl = "https://localhost/Credits" };

    [Theory]
    [InlineData("returned", "returned")]
    [InlineData("canceled", "canceled")]
    [InlineData("success", null)]
    [InlineData("<script>test</script>", null)]
    public async Task Retour_Stripe_ne_modifie_pas_le_solde_et_filtre_le_message(string payment, string? notice)
    {
        var credits = new Credits();
        var controller = new CreditsController(credits, Options.Create(Ready));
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
        var controller = new CreditsController(new Credits(), Options.Create(new StripeOptions()));
        Prepare(controller);
        var model = Assert.IsType<CreditsViewModel>(Assert.IsType<ViewResult>(await controller.Index(null)).Model);
        Assert.False(model.CheckoutAvailable);
        Assert.Equal(10, model.Overview.Balance);
    }

    [Fact]
    public async Task Identite_absente_refuse_la_lecture()
    {
        var credits = new Credits();
        var controller = new CreditsController(credits, Options.Create(Ready));
        Prepare(controller, false);
        Assert.IsType<UnauthorizedResult>(await controller.Index(null));
        Assert.Null(credits.UserId);
    }

    [Theory]
    [InlineData(false, "package")]
    [InlineData(true, "unavailable")]
    public async Task Checkout_en_echec_revient_sur_la_page_avec_message(bool configurationError, string expected)
    {
        var controller = new PaymentsController(new Payments(configurationError), NullLogger<PaymentsController>.Instance);
        Prepare(controller);
        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Checkout(1, default));
        Assert.Equal("Credits", redirect.ControllerName);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal(expected, controller.TempData[CreditsController.ErrorKey]);
    }
    private sealed class Payments(bool configurationError) : IPaymentService
    {
        public Task<CheckoutDto?> CreateCheckoutAsync(string userId, int packageId, CancellationToken cancellationToken = default)
        {
            Assert.Equal("alice", userId);
            if (configurationError) throw new PaymentConfigurationException();
            return Task.FromResult<CheckoutDto?>(null);
        }
        public Task<WebhookResult> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
