namespace sleeptracker.DTOs.Payments;

public sealed record CheckoutDto(string SessionId, string Url);
// URL absolues de retour vers l'application, construites à partir de la requête qui lance l'achat.
public sealed record CheckoutReturnUrls(string SuccessUrl, string CancelUrl);
public enum WebhookResult { Processed, Ignored, InvalidSignature, InvalidPayment, UnknownOrder }
