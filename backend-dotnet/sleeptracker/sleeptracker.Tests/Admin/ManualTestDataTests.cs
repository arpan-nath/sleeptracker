using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class ManualTestDataTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Jeu_explicite_interdit_hors_developpement_et_sans_doublons()
    {
        var ordinary = await TestAccounts.CreateAsync(factory, "User");
        var environment = factory.Services.GetRequiredService<IHostEnvironment>();
        var previous = environment.EnvironmentName;
        await Assert.ThrowsAsync<InvalidOperationException>(() => ManualTestData.SeedAsync(factory.Services));
        try
        {
            environment.EnvironmentName = "Development";
            await ManualTestData.SeedAsync(factory.Services);
            await ManualTestData.SeedAsync(factory.Services);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(36, await db.Users.CountAsync(u => u.Id.StartsWith("manual78-")));
            Assert.Equal(360, await db.SleepEntries.CountAsync(e => e.UserId.StartsWith("manual78-")));
            Assert.Equal(360, await db.HabitEntries.CountAsync(e => e.UserId.StartsWith("manual78-")));
            Assert.Equal(24, await db.Articles.CountAsync(a => a.Slug.StartsWith("demonstration-manuelle-78-")));
            Assert.Equal(36, await db.CreditTransactions.CountAsync(t => t.ReferenceId.StartsWith("manual78:achat:")));
            Assert.Equal(108, await db.AuditLogs.CountAsync(a => a.PerformedByUserId != null && a.PerformedByUserId.StartsWith("manual78-")));
            Assert.Equal(ordinary.Email, (await db.Users.SingleAsync(u => u.Id == ordinary.Id)).Email);
            var ordinaryCreatedAt = (await db.Users.AsNoTracking().SingleAsync(u => u.Id == ordinary.Id)).CreatedAt;
            await ManualTestHistory.SeedAsync(factory.Services, generateReports: false);
            var expandedNights = await db.SleepEntries.CountAsync(e => e.UserId.StartsWith("manual78-"));
            var activity = await db.AccountActivityDays.CountAsync();
            var visits = await db.ArticleVisitDays.CountAsync();
            Assert.True(expandedNights > 1900);
            Assert.True(activity > 500);
            Assert.Equal(1080, visits);
            Assert.Equal(ordinaryCreatedAt, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == ordinary.Id)).CreatedAt);
            await ManualTestHistory.SeedAsync(factory.Services, generateReports: false);
            Assert.Equal(expandedNights, await db.SleepEntries.CountAsync(e => e.UserId.StartsWith("manual78-")));
            Assert.Equal(activity, await db.AccountActivityDays.CountAsync());
            Assert.Equal(visits, await db.ArticleVisitDays.CountAsync());
            var nights = await db.SleepEntries.Where(e => e.UserId == "manual78-001").ToListAsync();
            Assert.True(nights.Max(e => e.Date).DayNumber - nights.Min(e => e.Date).DayNumber > 170);
            Assert.Contains(nights, n => DateOnly.FromDateTime(n.CreatedAt) > n.Date);
            Assert.False(await db.UserRoles.AnyAsync(ur => ur.UserId.StartsWith("manual78-") && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == "SuperAdmin")));
        }
        finally { environment.EnvironmentName = previous; }
    }
}
