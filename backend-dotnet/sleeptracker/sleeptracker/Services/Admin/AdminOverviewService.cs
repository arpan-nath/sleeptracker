using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;

namespace sleeptracker.Services;

public sealed class AdminOverviewService(ApplicationDbContext db) : IAdminOverviewService
{
    public async Task<AdminOverviewDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var registrations = await db.Users.LongCountAsync(cancellationToken);
        var reports = await db.Reports.LongCountAsync(cancellationToken);
        // Le webhook confirmé écrit Purchase. Les commandes en attente et annulées ne comptent pas.
        // Les achats anonymisés après suppression du compte restent des ventes.
        var credits = await db.CreditTransactions
            .Where(t => t.Type == CreditTransactionType.Purchase)
            .SumAsync(t => (long?)t.Amount, cancellationToken) ?? 0;
        return new(registrations, reports, credits);
    }
}
