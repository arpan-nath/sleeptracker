using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Credits;
using sleeptracker.DTOs.Payments;
using sleeptracker.Enums;
using sleeptracker.Services;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Payments;

namespace sleeptracker.Controllers.Api;

[Route("api/credits")]
public sealed class CreditsApiController(
    ICreditService credits,
    IPaymentService payments,
    IOptions<StripeOptions> stripe,
    IOptions<IdentityServerSettings> identityServer,
    IHostEnvironment environment,
    ILogger<CreditsApiController> logger,
    IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    [HttpGet]
    [ProducesResponseType<CreditsOverviewApiDto>(StatusCodes.Status200OK)]
    public async Task<CreditsOverviewApiDto> Get(CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var overview = await credits.GetAsync(UserId, cancellationToken);
        return new CreditsOverviewApiDto(
            overview.Balance,
            overview.Transactions.Select(t => new CreditTransactionApiDto(
                t.Id, TypeName(t.Type), t.Amount, t.Balance, t.CreatedAt)).ToList(),
            overview.Packages.Select(p => new CreditPackageApiDto(p.Id, p.Credits, p.PriceUsd)).ToList(),
            overview.ReferralCode,
            overview.Transactions.Count(t => t.Type == CreditTransactionType.ReferralReward),
            ReferralService.RewardLimit,
            ReferralService.NightsRequired,
            CanCheckout());
    }

    [HttpPost("checkout")]
    [ProducesResponseType<CreditCheckoutApiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CreditCheckoutApiDto>> CreateCheckout(
        [FromBody] CreateCreditCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        CheckoutReturnUrls returnUrls;
        try { returnUrls = CreateReturnUrls(); }
        catch (PaymentConfigurationException)
        {
            return CheckoutUnavailable();
        }

        try
        {
            var checkout = await payments.CreateCheckoutAsync(UserId, request.PackageId, returnUrls, cancellationToken);
            if (checkout is null)
                return NotFoundProblem("This offer is no longer available. Choose an available offer below.");
            return Ok(new CreditCheckoutApiDto(checkout.Url));
        }
        catch (PaymentConfigurationException)
        {
            return CheckoutUnavailable();
        }
        catch (Stripe.StripeException)
        {
            logger.LogWarning("Création de session Checkout indisponible.");
            return CheckoutUnavailable();
        }
    }

    private bool CanCheckout()
    {
        try
        {
            _ = CreateReturnUrls();
            return true;
        }
        catch (PaymentConfigurationException)
        {
            return false;
        }
    }

    private CheckoutReturnUrls CreateReturnUrls()
    {
        var requestBaseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
        stripe.Value.ValidateCheckout();
        stripe.Value.ValidateWebhook();
        if (stripe.Value.ReturnBaseUrl(environment.IsDevelopment(), requestBaseUrl) is null
            || ReactOrigin() is not { } origin)
            throw new PaymentConfigurationException();

        var creditsUrl = $"{origin}{ApiAuth.ReactBasePath}credits";
        var successUrl = $"{creditsUrl}?payment=returned";
        var cancelUrl = $"{creditsUrl}?payment=canceled";
        if (!StripeOptions.IsValidReturnUrl(successUrl) || !StripeOptions.IsValidReturnUrl(cancelUrl))
            throw new PaymentConfigurationException();
        return new CheckoutReturnUrls(successUrl, cancelUrl);
    }

    private string? ReactOrigin()
    {
        var allowed = identityServer.Value.ReactOrigins
            .Select(value => Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ? uri : null)
            .Where(uri => uri is not null
                          && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                          && string.IsNullOrEmpty(uri.UserInfo)
                          && uri.AbsolutePath == "/"
                          && uri.Query.Length == 0
                          && uri.Fragment.Length == 0)
            .Select(uri => uri!.GetLeftPart(UriPartial.Authority))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (Uri.TryCreate(Request.Headers.Origin.ToString(), UriKind.Absolute, out var requestOrigin))
        {
            var requestAuthority = requestOrigin.GetLeftPart(UriPartial.Authority);
            if (allowed.FirstOrDefault(value => string.Equals(value, requestAuthority, StringComparison.OrdinalIgnoreCase)) is { } matched)
                return matched;
        }

        return allowed.FirstOrDefault();
    }

    private ObjectResult CheckoutUnavailable() =>
        Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
            title: Localizer["Purchases are temporarily unavailable. Your existing credits remain available."]);

    private static string TypeName(CreditTransactionType type) => type switch
    {
        CreditTransactionType.FreeGrant => nameof(CreditTransactionType.FreeGrant),
        CreditTransactionType.Purchase => nameof(CreditTransactionType.Purchase),
        CreditTransactionType.Spend => nameof(CreditTransactionType.Spend),
        CreditTransactionType.ReferralReward => nameof(CreditTransactionType.ReferralReward),
        _ => "Other"
    };
}
