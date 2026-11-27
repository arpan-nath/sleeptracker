namespace sleeptracker.Services.Payments;

public sealed class StripeOptions
{
    public string SecretKey { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public string SuccessUrl { get; set; } = "";
    public string CancelUrl { get; set; } = "";

    public void ValidateCheckout()
    {
        if (!(SecretKey.StartsWith("sk_test_", StringComparison.Ordinal) || SecretKey.StartsWith("rk_test_", StringComparison.Ordinal))
            || !ValidUrl(SuccessUrl) || !ValidUrl(CancelUrl))
            throw new PaymentConfigurationException();
    }

    public void ValidateWebhook()
    {
        if (!WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal))
            throw new PaymentConfigurationException();
    }

    private static bool ValidUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback)
        && string.IsNullOrEmpty(uri.UserInfo);
}

public sealed class PaymentConfigurationException : Exception
{
    public PaymentConfigurationException() : base("Configuration Stripe de test manquante ou invalide.") { }
}
