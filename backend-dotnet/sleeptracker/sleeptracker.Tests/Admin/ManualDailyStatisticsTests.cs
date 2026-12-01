using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class ManualDailyStatisticsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Trente_jours_avec_plusieurs_evenements_sans_doublons_ni_modification_des_comptes_existants()
    {
        var ordinary = await TestAccounts.CreateAsync(factory, "User");
        var environment = factory.Services.GetRequiredService<IHostEnvironment>();
        var previous = environment.EnvironmentName;
        await Assert.ThrowsAsync<InvalidOperationException>(() => ManualDailyStatistics.SeedAsync(factory.Services, false));
        try
        {
            environment.EnvironmentName = "Development";
            await ManualDailyStatistics.SeedAsync(factory.Services, false);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var users = await db.Users.Where(u => u.Id.StartsWith("manual78-daily-")).ToListAsync();
            var days = users.GroupBy(u => u.CreatedAt.Date).ToList();
            Assert.Equal(30, days.Count);
            Assert.All(days, day => Assert.InRange(day.Count(), 2, 6));
            Assert.True(days.Select(day => day.Count()).Distinct().Count() > 1);
            var total = users.Count;
            Assert.Equal(total, await db.CreditTransactions.CountAsync(t => t.ReferenceId.StartsWith("manual78:daily:")));
            Assert.Equal(30, await db.ArticleVisitDays.CountAsync());
            await ManualDailyStatistics.SeedAsync(factory.Services, false);
            Assert.Equal(total, await db.Users.CountAsync(u => u.Id.StartsWith("manual78-daily-")));
            Assert.Equal(total, await db.CreditTransactions.CountAsync(t => t.ReferenceId.StartsWith("manual78:daily:")));
            Assert.Equal(30, await db.ArticleVisitDays.CountAsync());
            Assert.Equal(ordinary.Email, (await db.Users.SingleAsync(u => u.Id == ordinary.Id)).Email);
        }
        finally { environment.EnvironmentName = previous; }
    }
}
