using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Services;

public sealed class ReferralService(ApplicationDbContext db, IDataProtectionProvider protection, TimeProvider time)
{
    public const int NightsRequired = 7;
    public const int RewardLimit = 5;
    public const int MaxCodeLength = 1024;

    private readonly IDataProtector protector = protection.CreateProtector("SleepTrack.Referral.v1");

    public string CreateCode(string userId) => protector.Protect(userId);

    public Task<string?> FindReferrerAsync(string? code, string? referredEmail, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > MaxCodeLength)
            return Task.FromResult<string?>(null);

        string referrer;
        try { referrer = protector.Unprotect(code); }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return Task.FromResult<string?>(null);
        }

        return ReferrersBelowLimit().Where(u => u.Id == referrer && u.NormalizedEmail != referredEmail)
            .Select(u => (string?)u.Id).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task AwardDueAsync(CancellationToken cancellationToken)
    {
        var ids = await EligibleReferrals().OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(cancellationToken);
        foreach (var id in ids)
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                // Le plafond, le nouveau solde et le marquage du parrainage sont validés ensemble,
                // comme les autres écritures concurrentes au registre de crédits.
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
                try
                {
                    var referral = await EligibleReferrals().SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
                    if (referral is null) return;

                    var balance = await db.CreditTransactions.Where(t => t.UserId == referral.ReferrerUserId)
                        .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
                        .Select(t => (int?)t.Balance).FirstOrDefaultAsync(cancellationToken) ?? 0;
                    var awardedAt = time.GetUtcNow().UtcDateTime;
                    db.CreditTransactions.Add(new CreditTransaction
                    {
                        UserId = referral.ReferrerUserId,
                        Type = CreditTransactionType.ReferralReward,
                        Amount = 1,
                        Balance = balance + 1,
                        ReferenceId = string.Create(CultureInfo.InvariantCulture, $"referral:{referral.Id}"),
                        CreatedAt = awardedAt
                    });
                    referral.RewardedAt = awardedAt;
                    await db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }
                finally
                {
                    db.ChangeTracker.Clear();
                }
            });
        }
    }

    private IQueryable<AppUser> ReferrersBelowLimit() => db.Users.Where(u => u.Status == AccountStatus.Active
        && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId
            && (r.Name == RegistrationRules.UserRole || r.Name == "Redacteur")))
        && db.CreditTransactions.Count(t => t.UserId == u.Id && t.Type == CreditTransactionType.ReferralReward) < RewardLimit);

    private IQueryable<Referral> EligibleReferrals() => db.Referrals.Where(r => r.RewardedAt == null
        && ReferrersBelowLimit().Any(u => u.Id == r.ReferrerUserId)
        && db.Users.Any(u => u.Id == r.ReferredUserId && u.Status == AccountStatus.Active)
        // L'index unique (UserId, Date) garantit une seule nuit comptée par date.
        && db.SleepEntries.Count(n => n.UserId == r.ReferredUserId && n.Date >= r.FirstEligibleDate) >= NightsRequired);
}
