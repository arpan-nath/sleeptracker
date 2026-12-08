using sleeptracker.DTOs.Credits;
using sleeptracker.Services.Payments;

namespace sleeptracker.Models.ViewModels.Credits;

public sealed record CreditsViewModel(CreditOverviewDto Overview, bool CheckoutAvailable, string? Notice)
{
    public string? ReferralUrl { get; init; }
    // Devise du fuseau horaire du profil ; null : prix en USD seulement.
    public LocalPrice? LocalPrice { get; init; }
}
