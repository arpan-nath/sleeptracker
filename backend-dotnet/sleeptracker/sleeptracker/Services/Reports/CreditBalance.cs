// Services/Reports/CreditBalance.cs — solde courant : dernier solde enregistré, départagé par Id (même convention
// que le tableau de bord, la page des crédits et le webhook Stripe).
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Reports;

internal static class CreditBalance
{
    public static async Task<int> OfAsync(ApplicationDbContext db, string userId, CancellationToken cancellationToken) =>
        await db.CreditTransactions.Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => (int?)t.Balance)
            .FirstOrDefaultAsync(cancellationToken) ?? 0;
}
