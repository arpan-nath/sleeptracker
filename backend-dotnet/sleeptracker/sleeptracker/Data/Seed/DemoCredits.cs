// Data/Seed/DemoCredits.cs — crédits offerts au compte de démonstration (développement seulement), comme à une
// inscription : sans eux, la démonstration des rapports premium serait bloquée. Une seule fois : un compte qui a déjà
// des transactions garde son solde.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Data.Seed;

public static class DemoCredits
{
    public static async Task SeedAsync(ApplicationDbContext context, string userId, TimeProvider? time = null)
    {
        if (await context.CreditTransactions.AnyAsync(t => t.UserId == userId)) return;

        context.CreditTransactions.Add(new CreditTransaction
        {
            UserId = userId, Type = CreditTransactionType.FreeGrant,
            Amount = RegistrationRules.FreeCredits, Balance = RegistrationRules.FreeCredits,
            ReferenceId = RegistrationRules.FreeCreditsReference, CreatedAt = (time ?? TimeProvider.System).GetUtcNow().UtcDateTime
        });
        await context.SaveChangesAsync();
    }
}
