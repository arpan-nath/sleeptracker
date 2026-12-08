namespace sleeptracker.DTOs.Credits;

public sealed record CreditsOverviewApiDto(
    int Balance,
    IReadOnlyList<CreditTransactionApiDto> Transactions,
    IReadOnlyList<CreditPackageApiDto> Packages,
    string? ReferralCode,
    int ReferralCreditsEarned,
    int ReferralRewardLimit,
    int ReferralNightsRequired,
    bool CheckoutAvailable,
    // Devise du fuseau horaire du profil (ISO 4217) et ses décimales ; null : prix en USD seulement.
    string? LocalCurrency = null,
    int LocalCurrencyDecimals = 2);

// Le registre interne conserve ReferenceId, mais le client n'en a pas besoin pour afficher l'historique.
public sealed record CreditTransactionApiDto(int Id, string Type, int Amount, int Balance, DateTime CreatedAt);

// LocalPrice : prix approximatif dans LocalCurrency (taux BCE) ; Stripe facture avec son propre taux.
public sealed record CreditPackageApiDto(int Id, int Credits, decimal PriceUsd, decimal? LocalPrice = null);

// Attribut sur le paramètre du constructeur : sur la propriété (property:), MVC refuse le record à chaque requête (500).
// Message : clé de SharedResource.{fr,en,es}.resx, la même que pour un forfait inexistant (404).
public sealed record CreateCreditCheckoutRequest(
    [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue,
        ErrorMessage = "This offer is no longer available. Choose an available offer below.")] int PackageId);

public sealed record CreditCheckoutApiDto(string Url);
