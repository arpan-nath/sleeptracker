using sleeptracker.Enums;

namespace sleeptracker.DTOs.Credits;

public sealed record CreditOverviewDto(
    int Balance,
    IReadOnlyList<CreditTransactionDto> Transactions,
    IReadOnlyList<CreditPackageDto> Packages)
{
    public string? ReferralCode { get; init; }
}

public sealed record CreditTransactionDto(
    int Id, CreditTransactionType Type, int Amount, int Balance, string ReferenceId, DateTime CreatedAt);

public sealed record CreditPackageDto(int Id, string Name, int Credits, decimal PriceUsd);
