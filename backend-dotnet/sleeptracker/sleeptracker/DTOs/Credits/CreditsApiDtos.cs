namespace sleeptracker.DTOs.Credits;

public sealed record CreditsOverviewApiDto(
    int Balance,
    IReadOnlyList<CreditTransactionApiDto> Transactions,
    IReadOnlyList<CreditPackageApiDto> Packages,
    string? ReferralCode,
    int ReferralCreditsEarned,
    int ReferralRewardLimit,
    int ReferralNightsRequired,
    bool CheckoutAvailable);

// Le registre interne conserve ReferenceId, mais le client n'en a pas besoin pour afficher l'historique.
public sealed record CreditTransactionApiDto(int Id, string Type, int Amount, int Balance, DateTime CreatedAt);

public sealed record CreditPackageApiDto(int Id, int Credits, decimal PriceUsd);

public sealed record CreateCreditCheckoutRequest([property: System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)] int PackageId);

public sealed record CreditCheckoutApiDto(string Url);
