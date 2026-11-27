using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Controllers;
using sleeptracker.DTOs.Payments;
using sleeptracker.Services.Payments;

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
        var controller = new PaymentsController(service, NullLogger<PaymentsController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };

        var response = Assert.IsAssignableFrom<StatusCodeResult>(await controller.Webhook(source.Token));

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(payload, service.Payload);
        Assert.Equal("signature-originale", service.Signature);
        Assert.Equal(source.Token, service.Token);
    }

    private sealed class RecordingService(WebhookResult result) : IPaymentService
    {
        public string? Payload { get; private set; }
        public string? Signature { get; private set; }
        public CancellationToken Token { get; private set; }
        public Task<CheckoutDto?> CreateCheckoutAsync(string userId, int packageId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
        public Task<WebhookResult> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken = default)
        {
            Payload = payload;
            Signature = signature;
            Token = cancellationToken;
            return Task.FromResult(result);
        }
    }
}
