using sleeptracker.DTOs.Credits;

namespace sleeptracker.Models.ViewModels.Credits;

public sealed record CreditsViewModel(CreditOverviewDto Overview, bool CheckoutAvailable, string? Notice)
{
    public string? ReferralUrl { get; init; }
}
