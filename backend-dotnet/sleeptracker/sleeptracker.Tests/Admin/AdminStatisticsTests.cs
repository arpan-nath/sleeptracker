using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Admin;

public sealed class AdminStatisticsTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminStatisticsService service;
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    }
    public AdminStatisticsTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        service = new(db, new Clock());
    }

    [Fact]
    public async Task Agregats_respectent_bornes_UTC_rapports_termines_et_comptes_distincts()
    {
        var day = new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc);
        var user = new AppUser { Id = "actif", UserName = "actif", DateOfBirth = new(2000,1,1), Timezone = "UTC", TargetSleepHours = 8, Goal = "Test", CreatedAt = day };
        db.Users.Add(user);
        db.AccountActivityDays.AddRange(new AccountActivityDay { UserId = user.Id, Date = new(2026,11,29) }, new AccountActivityDay { UserId = user.Id, Date = new(2026,11,30) });
        db.SiteActivityCollections.Add(new() { Id = 1, StartedAt = day });
        db.ArticleVisitDays.Add(new() { ArticleId = 123, Date = new(2026,11,29), Views = 3 });
        db.Reports.AddRange(new Report { UserId = user.Id, CreatedAt = day, PdfPath = "ready.pdf", DateRangeStart = new(2026,11,28), DateRangeEnd = new(2026,11,29) },
            new Report { UserId = user.Id, CreatedAt = day, DateRangeStart = new(2026,11,28), DateRangeEnd = new(2026,11,29) });
        db.CreditTransactions.AddRange(new CreditTransaction { UserId = user.Id, Type = CreditTransactionType.Purchase, Amount = 10, Balance = 10, ReferenceId = "achat", CreatedAt = day },
            new CreditTransaction { UserId = user.Id, Type = CreditTransactionType.Purchase, Amount = 50, Balance = 60, ReferenceId = "hors-periode", CreatedAt = day.AddDays(-1) });
        await db.SaveChangesAsync();
        var result = await service.GetAsync(new(2026,11,29), new(2026,11,30), StatisticsPeriod.Day, default);
        Assert.Equal(2, result.Points.Count);
        Assert.Equal(1, result.Points.Sum(p => p.Registrations));
        Assert.Equal(1, result.Points.Sum(p => p.Reports));
        Assert.Equal(10, result.Points.Sum(p => p.Credits));
        Assert.Equal(1, result.ActiveAccounts); // deux jours, un seul compte
        Assert.Equal(2, result.Points.Sum(p => p.ActiveAccounts));
        Assert.Equal(3, Assert.Single(result.Articles).Views);
        Assert.Null(result.Articles[0].Title); // statistiques anonymes conservées après suppression
        var overview = await new AdminOverviewService(db, new Clock()).GetAsync();
        var month = await service.GetAsync(new(2026,11,1), new(2026,11,30), StatisticsPeriod.Month, default);
        Assert.Equal(1, Assert.Single(month.Points).ActiveAccounts);
        Assert.Equal(overview.GeneratedReports, month.Points.Sum(p => p.Reports));
        Assert.Equal(overview.Registrations, month.Points.Sum(p => p.Registrations));
        Assert.Equal(overview.SoldCredits, month.Points.Sum(p => p.Credits));
        var before = await service.GetAsync(new(2026,11,1), new(2026,11,28), StatisticsPeriod.Month, default);
        Assert.False(Assert.Single(before.Points).ActivityMeasured);
    }

    [Fact]
    public async Task Base_vide_et_periodes_sans_collecte_ne_fabriquent_pas_d_historique()
    {
        var result = await service.GetAsync(new(2026,11,28), new(2026,11,30), StatisticsPeriod.Day, default);
        Assert.Equal(3, result.Points.Count);
        Assert.Null(result.CollectionStartedAt);
        Assert.All(result.Points, p => { Assert.Equal(0, p.Credits); Assert.False(p.ActivityMeasured); });
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(new(2026,11,30), new(2026,11,29), StatisticsPeriod.Day, default));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(new(2026,1,1), new(2027,1,1), StatisticsPeriod.Day, default));
    }

    [Theory]
    [InlineData(StatisticsPeriod.Day, 2026,11,29)]
    [InlineData(StatisticsPeriod.Week, 2026,11,23)]
    [InlineData(StatisticsPeriod.Month, 2026,11,1)]
    [InlineData(StatisticsPeriod.Year, 2026,1,1)]
    public void Regroupement_semaines_ISO_et_limites_calendaires(StatisticsPeriod period, int year, int month, int day) =>
        Assert.Equal(new DateOnly(year,month,day), AdminStatisticsService.Bucket(new(2026,11,29), period));

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
