namespace sleeptracker.Services.Payments;

public sealed class StripeOptions
{
    public string SecretKey { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    // Adresse publique de l'app (ex. https://sleeptrack.example), base des URL de retour de Checkout.
    // Jamais déduite de l'en-tête Host hors développement : derrière un proxy, il peut viser une adresse interne.
    public string? PublicBaseUrl { get; set; }

    public void ValidateCheckout()
    {
        if (!(SecretKey.StartsWith("sk_test_", StringComparison.Ordinal) || SecretKey.StartsWith("rk_test_", StringComparison.Ordinal)))
            throw new PaymentConfigurationException();
    }

    public void ValidateWebhook()
    {
        if (!WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal))
            throw new PaymentConfigurationException();
    }

    // Adresse configurée ; en développement seulement, celle de la requête (profil http ou https).
    // Null si aucune base sûre : la page désactive alors l'achat et Checkout n'est pas lancé.
    public string? ReturnBaseUrl(bool development, string requestBaseUrl)
    {
        var configured = (PublicBaseUrl ?? "").Trim().TrimEnd('/');
        if (IsValidBaseUrl(configured, development)) return configured;
        return development && IsValidBaseUrl(requestBaseUrl, true) ? requestBaseUrl : null;
    }

    // Hors développement : HTTPS seulement, jamais l'adresse de boucle locale (le client y serait renvoyé).
    private static bool IsValidBaseUrl(string value, bool development) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (development ? IsValidReturnUrl(value) : uri.Scheme == "https" && !uri.IsLoopback)
        && string.IsNullOrEmpty(uri.UserInfo) && uri.Query.Length == 0 && uri.Fragment.Length == 0;

    // HTTPS exigé, sauf HTTP sur l'adresse de boucle locale (développement).
    public static bool IsValidReturnUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback)
        && string.IsNullOrEmpty(uri.UserInfo);
}

public sealed class PaymentConfigurationException : Exception
{
    public PaymentConfigurationException() : base("Configuration Stripe de test manquante ou invalide.") { }
}
