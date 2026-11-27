namespace sleeptracker.DTOs.Payments;

public sealed record CheckoutDto(string SessionId, string Url);
public enum WebhookResult { Processed, Ignored, InvalidSignature, InvalidPayment, UnknownOrder }
