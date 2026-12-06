using sleeptracker.DTOs.Admin;
using sleeptracker.Services.Admin.Ai;
namespace sleeptracker.Tests.Admin;

public sealed class AdminReportCacheTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026,12,5,12,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private static AdminSummaryResult Report => new(new(new(2026,11,1),new(2026,11,30),new(2026,10,2),new(2026,10,31),[]),
        new("Bilan",[],"Limites"),new(2026,12,5,12,0,0,DateTimeKind.Utc),StatisticsPeriod.Week);

    [Fact]
    public void Isole_le_mode_et_les_dates_de_reference()
    {
        using var cache = new AdminReportCache(new Clock());
        var report = Report with { Data = Report.Data with { ComparisonMode = StatisticsComparisonMode.Custom } };
        cache.Save("alice", "fr", ["SuperAdmin"], report);
        Assert.Null(cache.Read("alice", "fr", ["SuperAdmin"], comparisonMode: StatisticsComparisonMode.None));
        Assert.Null(cache.Read("alice", "fr", ["SuperAdmin"], comparisonMode: StatisticsComparisonMode.Custom, referenceFrom: new(2026,10,3), referenceTo: report.Data.PreviousTo));
        Assert.Same(report, cache.Read("alice", "fr", ["SuperAdmin"], comparisonMode: StatisticsComparisonMode.Custom, referenceFrom: report.Data.PreviousFrom, referenceTo: report.Data.PreviousTo));
    }

    [Fact]
    public void Revue_du_jour_expire_a_minuit_utc()
    {
        var clock = new Clock { Now = new(2026,12,5,23,55,0,TimeSpan.Zero) };
        using var cache = new AdminReportCache(clock);
        var report = Report with { Data = Report.Data with { Today = new(new(2026,12,5), []) } };
        cache.Save("alice", "fr", ["SuperAdmin"], report);
        Assert.NotNull(cache.Read("alice", "fr", ["SuperAdmin"]));
        clock.Now = clock.Now.AddMinutes(5);
        Assert.Null(cache.Read("alice", "fr", ["SuperAdmin"]));
    }

    [Fact]
    public void Isole_compte_langue_periode_et_regroupement()
    {
        using var cache = new AdminReportCache(new Clock());
        var report=Report;
        cache.Save("alice","fr",["SuperAdmin"],report);
        Assert.Same(report,cache.Read("alice","fr",["SuperAdmin"]));
        Assert.Null(cache.Read("bob","fr",["SuperAdmin"]));
        Assert.Null(cache.Read("alice","es",["SuperAdmin"]));
        Assert.Null(cache.Read("alice","fr",["SuperAdmin"],from:new(2026,11,2)));
        Assert.Null(cache.Read("alice","fr",["SuperAdmin"],period:StatisticsPeriod.Day));
        Assert.Same(report,cache.Read("alice","fr",["SuperAdmin"],report.Data.From,report.Data.To,StatisticsPeriod.Week));
    }
    [Fact]
    public void Changement_de_roles_invalide_et_ne_ressuscite_pas_le_rapport()
    {
        using var cache=new AdminReportCache(new Clock());
        cache.Save("alice","fr",["SuperAdmin"],Report);
        Assert.Null(cache.Read("alice","fr",["AdminMateriel"]));
        Assert.Null(cache.Read("alice","fr",["SuperAdmin"]));
    }
    [Fact]
    public void Expire_apres_trente_minutes_sans_prolongation_a_la_lecture()
    {
        var clock=new Clock(); using var cache=new AdminReportCache(clock);
        cache.Save("alice","fr",["SuperAdmin"],Report);
        clock.Now=clock.Now.AddMinutes(29);
        Assert.NotNull(cache.Read("alice","fr",["SuperAdmin"]));
        clock.Now=clock.Now.AddMinutes(1);
        Assert.Null(cache.Read("alice","fr",["SuperAdmin"]));
    }
}
