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
    public async Task Comparaison_personnalisee_utilise_les_dates_choisies_et_les_moyennes()
    {
        db.Users.AddRange(
            new AppUser { Id = "first", UserName = "first", CreatedAt = new(2026,11,2) },
            new AppUser { Id = "second", UserName = "second", CreatedAt = new(2026,11,3) },
            new AppUser { Id = "reference", UserName = "reference", CreatedAt = new(2026,11,20) });
        await db.SaveChangesAsync();
        var result = await service.GetAsync(new(2026,11,1),new(2026,11,4),StatisticsPeriod.Day,default,
            StatisticsComparisonMode.Custom,new(2026,11,20),new(2026,11,21));
        Assert.Equal(new DateOnly(2026,11,20), result.Comparison!.PreviousFrom);
        var row = result.Comparison.Metrics.Single(m => m.Label == "Registered accounts");
        Assert.Equal(2,row.Current); Assert.Equal(1,row.Previous);
        Assert.Equal(0.5m,row.CurrentDailyAverage); Assert.Equal(0.5m,row.PreviousDailyAverage);
        Assert.Equal(0m,row.DailyAverageDifference); Assert.Null(row.Difference); Assert.Null(row.PercentChange);
        Assert.Null(result.Comparison.Metrics.Single(m => m.Label == "Active accounts").CurrentDailyAverage);
        var none = await service.GetAsync(new(2026,11,1),new(2026,11,4),StatisticsPeriod.Day,default,StatisticsComparisonMode.None);
        Assert.Null(none.Comparison);
        Assert.Equal(2,none.ObservedMetrics!.Single(m => m.Label == "Registered accounts").Current);
        Assert.All(none.ObservedMetrics!, m => { Assert.Null(m.Previous); Assert.Null(m.Difference); });
    }

    [Fact]
    public async Task Reference_invalide_refusee_seulement_en_mode_personnalise()
    {
        Assert.Equal("referenceFrom", service.ValidateComparison(new(2026,11,1),new(2026,11,4),StatisticsPeriod.Day,StatisticsComparisonMode.Custom,null,null)!.Value.Field);
        Assert.Equal("referenceTo", service.ValidateComparison(new(2026,11,1),new(2026,11,4),StatisticsPeriod.Day,StatisticsComparisonMode.Custom,new(2026,11,2),new(2026,11,1))!.Value.Field);
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(new(2026,11,1),new(2026,11,4),StatisticsPeriod.Day,default,
            StatisticsComparisonMode.Custom,new(2026,11,1),new(2026,12,1)));
        var partial = await service.GetAsync(new(2026,11,1),new(2026,11,4),StatisticsPeriod.Day,default,
            StatisticsComparisonMode.Custom,new(2026,11,29),new(2026,11,30));
        Assert.All(partial.Comparison!.Metrics, m => Assert.Null(m.DailyAverageDifference));
        Assert.Null(service.ValidateComparison(new(2026,11,1),new(2026,11,4),StatisticsPeriod.Day,StatisticsComparisonMode.None,null,null));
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

    [Theory]
    [InlineData(StatisticsPeriod.Day)]
    [InlineData(StatisticsPeriod.Week)]
    [InlineData(StatisticsPeriod.Month)]
    public async Task Compare_deux_periodes_egales_et_dedoublonne_les_comptes(StatisticsPeriod grouping)
    {
        var first = new DateTime(2026,11,25,0,0,0,DateTimeKind.Utc);
        db.Users.AddRange(new AppUser { Id="a", CreatedAt=first }, new AppUser { Id="b", CreatedAt=first.AddDays(2) });
        db.SiteActivityCollections.Add(new() { Id=1, StartedAt=first });
        db.AccountActivityDays.AddRange(
            new() { UserId="a", Date=new(2026,11,25) }, new() { UserId="a", Date=new(2026,11,26) },
            new() { UserId="a", Date=new(2026,11,27) }, new() { UserId="a", Date=new(2026,11,28) }, new() { UserId="b", Date=new(2026,11,28) });
        db.CreditTransactions.AddRange(
            new() { UserId="a", Type=CreditTransactionType.Purchase, Amount=10, Balance=10, ReferenceId="prev", CreatedAt=first },
            new() { UserId="a", Type=CreditTransactionType.Purchase, Amount=17, Balance=27, ReferenceId="curr", CreatedAt=first.AddDays(2) },
            new() { UserId="a", Type=CreditTransactionType.FreeGrant, Amount=100, Balance=127, ReferenceId="free", CreatedAt=first.AddDays(2) },
            new() { UserId="a", Type=CreditTransactionType.Purchase, Amount=99, Balance=226, ReferenceId="outside", CreatedAt=first.AddDays(4) });
        db.ArticleVisitDays.AddRange(new() { ArticleId=123, Date=new(2026,11,25), Views=4 },
            new() { ArticleId=123, Date=new(2026,11,27), Views=1 });
        db.Reports.AddRange(new Report { UserId="a", CreatedAt=first.AddDays(2), PdfPath="ready.pdf" },
            new Report { UserId="a", CreatedAt=first.AddDays(2) });
        await db.SaveChangesAsync();
        var comparison = (await service.GetAsync(new(2026,11,27),new(2026,11,28),grouping,default)).Comparison!;
        Assert.Equal(new DateOnly(2026,11,25), comparison.PreviousFrom);
        Assert.Equal(new DateOnly(2026,11,26), comparison.PreviousTo);
        var active = comparison.Metrics.Single(m=>m.Label=="Active accounts");
        Assert.Equal(2,active.Current); Assert.Equal(1,active.Previous);
        Assert.Equal(1,active.Difference); Assert.Equal(100m,active.PercentChange);
        var credits = comparison.Metrics.Single(m=>m.Label=="Credits sold");
        Assert.Equal(17,credits.Current); Assert.Equal(10,credits.Previous);
        Assert.Equal(7,credits.Difference); Assert.Equal(70m,credits.PercentChange);
        var views = comparison.Metrics.Single(m=>m.Label=="Article views");
        Assert.Equal(-3,views.Difference); Assert.Equal(-75m,views.PercentChange);
        var reports = comparison.Metrics.Single(m=>m.Label=="Completed reports");
        Assert.Equal(1,reports.Current); Assert.Equal(0,reports.Previous);
        Assert.Equal(1,reports.Difference); Assert.Null(reports.PercentChange);
    }

    [Fact]
    public async Task Periodes_incompletes_et_limite_calendrier_ne_fabriquent_pas_d_evolution()
    {
        db.SiteActivityCollections.Add(new() { Id=1, StartedAt=new DateTime(2026,11,27,12,0,0,DateTimeKind.Utc) });
        await db.SaveChangesAsync();
        var comparison = (await service.GetAsync(new(2026,11,27),new(2026,11,28),StatisticsPeriod.Day,default)).Comparison!;
        var activity = comparison.Metrics.Single(m=>m.Label=="Active accounts");
        Assert.False(activity.CurrentComplete); Assert.False(activity.PreviousComplete);
        Assert.Null(activity.Previous); Assert.Null(activity.Difference); Assert.Null(activity.PercentChange);
        var credits = comparison.Metrics.Single(m=>m.Label=="Credits sold");
        Assert.Equal(0,credits.Difference); Assert.Null(credits.PercentChange);
        var today = (await service.GetAsync(new(2026,11,30),new(2026,11,30),StatisticsPeriod.Day,default)).Comparison!;
        Assert.All(today.Metrics, m => { Assert.False(m.CurrentComplete); Assert.Null(m.Difference); });
        Assert.Null((await service.GetAsync(DateOnly.MinValue,DateOnly.MinValue,StatisticsPeriod.Day,default)).Comparison);
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
