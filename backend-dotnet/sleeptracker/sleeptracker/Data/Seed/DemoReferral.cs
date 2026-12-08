// Data/Seed/DemoReferral.cs — compte ami parrainé par demo@sleeptracker.local (développement seulement).
// Crée ami.demo@sleeptracker.local avec 8 nuits et habitudes récentes (au-dessus du seuil de 7 nuits de
// ReferralService), enregistre le lien de parrainage et déclenche l'attribution de la récompense (+1 crédit)
// afin que l'historique des crédits du compte démo affiche immédiatement une récompense de parrainage.
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Data.Seed;

public static class DemoReferral
{
    public const string FriendEmail = "ami.demo@sleeptracker.local";
    private const string DefaultTimeZone = "America/Toronto";

    public static async Task SeedAsync(IServiceProvider services, AppUser demo, CancellationToken cancellationToken = default)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var userClock = services.GetRequiredService<IUserClock>();
        var scores = services.GetRequiredService<ISleepScoreService>();
        var referrals = services.GetRequiredService<ReferralService>();
        var time = services.GetRequiredService<TimeProvider>();

        var now = time.GetUtcNow().UtcDateTime;
        var friend = await EnsureFriendAccountAsync(userManager, context, now, cancellationToken);

        await DemoCredits.SeedAsync(context, friend.Id, time);

        var today = await userClock.GetTodayAsync(friend.Id, cancellationToken);
        var zone = string.IsNullOrWhiteSpace(friend.Timezone) ? DefaultTimeZone : friend.Timezone;

        var existingSleepDates = (await context.SleepEntries.AsNoTracking()
            .Where(e => e.UserId == friend.Id)
            .Select(e => e.Date)
            .ToListAsync(cancellationToken)).ToHashSet();

        var existingHabitDates = (await context.HabitEntries.AsNoTracking()
            .Where(h => h.UserId == friend.Id)
            .Select(h => h.Date)
            .ToListAsync(cancellationToken)).ToHashSet();

        var addedEntries = false;

        // 8 nuits récentes (offset 7..0) : respecte le seuil de 7 nuits distinctes depuis FirstEligibleDate.
        for (var offset = 7; offset >= 0; offset--)
        {
            var date = today.AddDays(-offset);
            if (!existingSleepDates.Contains(date))
            {
                var wakeTime = new TimeOnly(6, 40).AddMinutes((offset % 3) * 10);
                var recordedAt = date.ToDateTime(wakeTime, DateTimeKind.Utc).AddMinutes(15);
                context.SleepEntries.Add(new SleepEntry
                {
                    UserId = friend.Id,
                    Date = date,
                    RecordedTimeZoneId = zone,
                    Bedtime = new TimeOnly(23, (offset % 3) * 10),
                    WakeTime = wakeTime,
                    SleepOnsetMinutes = 12 + (offset % 3) * 4,
                    Awakenings = offset % 2,
                    QualityRating = 7 + (offset % 3),
                    RefreshmentRating = 7 + (offset % 2),
                    Notes = "Nuit enregistrée par le compte ami parrainé.",
                    CreatedAt = recordedAt < now ? recordedAt : now
                });
                addedEntries = true;
            }

            var habitDate = date.AddDays(-1);
            if (!existingHabitDates.Contains(habitDate))
            {
                context.HabitEntries.Add(new HabitEntry
                {
                    UserId = friend.Id,
                    Date = habitDate,
                    RecordedTimeZoneId = zone,
                    CaffeineLastTime = new TimeOnly(11 + (offset % 3), 30),
                    AlcoholDrinks = offset == 5 ? 1 : 0,
                    ScreenMinutesBeforeBed = (offset % 3) * 15,
                    ExerciseMinutes = offset % 2 == 0 ? 35 : 15,
                    StressLevel = 3 + (offset % 3),
                    NapMinutes = 0,
                    Notes = "Habitudes du compte ami parrainé."
                });
                addedEntries = true;
            }
        }

        if (addedEntries)
            await context.SaveChangesAsync(cancellationToken);

        var totalNights = await context.SleepEntries.CountAsync(e => e.UserId == friend.Id, cancellationToken);
        var totalScores = await context.SleepScores.CountAsync(s => s.UserId == friend.Id, cancellationToken);
        if (addedEntries || totalScores < totalNights)
            await scores.RecalculateAllAsync(friend.Id, cancellationToken);

        if (!await context.Referrals.AnyAsync(r => r.ReferredUserId == friend.Id, cancellationToken))
        {
            context.Referrals.Add(new Referral
            {
                ReferrerUserId = demo.Id,
                ReferredUserId = friend.Id,
                FirstEligibleDate = today.AddDays(-10)
            });
            await context.SaveChangesAsync(cancellationToken);
        }

        // Attribue le crédit de parrainage (+1) au compte démo si le parrainage n'a pas encore été récompensé.
        await referrals.AwardDueAsync(cancellationToken);
    }

    private static async Task<AppUser> EnsureFriendAccountAsync(
        UserManager<AppUser> userManager,
        ApplicationDbContext context,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var existing = await userManager.FindByEmailAsync(FriendEmail);
        if (existing is not null)
        {
            if (!await context.UserPreferences.AnyAsync(p => p.UserId == existing.Id, cancellationToken))
            {
                context.UserPreferences.Add(new UserPreference
                {
                    UserId = existing.Id,
                    PreferredLanguage = "fr",
                    Theme = Theme.Crepuscule,
                    AutomaticTheme = true
                });
                await context.SaveChangesAsync(cancellationToken);
            }
            return existing;
        }

        var friend = new AppUser
        {
            UserName = FriendEmail,
            Email = FriendEmail,
            EmailConfirmed = true,
            DateOfBirth = new DateOnly(1998, 6, 15),
            Timezone = DefaultTimeZone,
            TargetSleepHours = 7.5m,
            Goal = "Retrouver un sommeil plus réparateur",
            CreatedAt = now.AddDays(-12),
            UpdatedAt = now.AddDays(-12),
            Status = AccountStatus.Active
        };

        var result = await userManager.CreateAsync(friend, DatabaseSeeder.DemoPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Impossible de créer le compte ami de démonstration : {errors}");
        }

        await userManager.AddToRoleAsync(friend, "User");

        context.UserPreferences.Add(new UserPreference
        {
            UserId = friend.Id,
            PreferredLanguage = "fr",
            Theme = Theme.Crepuscule,
            AutomaticTheme = true
        });
        await context.SaveChangesAsync(cancellationToken);
        return friend;
    }
}
