using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Credits;
using sleeptracker.Enums;

namespace sleeptracker.Services;

public sealed class CreditService(ApplicationDbContext db, ReferralService referrals) : ICreditService
{
    public async Task<CreditOverviewDto> GetAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var transactions = await db.CreditTransactions.AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => new CreditTransactionDto(t.Id, t.Type, t.Amount, t.Balance, t.ReferenceId, t.CreatedAt))
            .ToListAsync(cancellationToken);

        var packages = await GetActivePackagesAsync(cancellationToken);

        // Même convention que le tableau de bord : dernier solde enregistré, départagé par Id.
        // Le solde et l'historique proviennent de la même lecture, même si un paiement arrive ensuite.
        var earned = transactions.Count(t => t.Type == CreditTransactionType.ReferralReward);
        return new CreditOverviewDto(transactions.FirstOrDefault()?.Balance ?? 0, transactions.AsReadOnly(), packages)
        {
            ReferralCode = earned < ReferralService.RewardLimit ? referrals.CreateCode(userId) : null
        };
    }

    public async Task<IReadOnlyList<CreditPackageDto>> GetActivePackagesAsync(CancellationToken cancellationToken = default) =>
        (await db.CreditPackages.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Id)
            .Select(p => new CreditPackageDto(p.Id, p.Name, p.Credits, p.PriceUsd))
            .ToListAsync(cancellationToken)).AsReadOnly();
}
