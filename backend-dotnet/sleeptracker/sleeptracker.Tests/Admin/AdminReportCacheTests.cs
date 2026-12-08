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
        // Changer de langue ne fait pas disparaître le rapport : l'original reste disponible pour être traduit (#103).
        Assert.Same(report,cache.Source("alice",["SuperAdmin"]));
        Assert.Null(cache.Source("bob",["SuperAdmin"]));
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

    private static AdminSummaryResult Traduction(AdminSummaryResult source, string langue)
        => source with { Report = new($"Bilan {langue}",[],$"Limites {langue}") };

    [Fact]
    public void Changement_de_langue_conserve_l_original_et_lit_la_traduction_dans_sa_langue()
    {
        using var cache=new AdminReportCache(new Clock());
        var report=Report;
        cache.Save("alice","fr",["SuperAdmin"],report);
        Assert.Null(cache.Read("alice","en",["SuperAdmin"]));
        var source=cache.Source("alice",["SuperAdmin"]);
        Assert.Same(report,source);
        var english=Traduction(source!,"en");
        Assert.Same(english,cache.AddTranslation("alice","en",["SuperAdmin"],source!,english));
        Assert.Same(english,cache.Read("alice","en",["SuperAdmin"]));
        Assert.Same(report.Data,cache.Read("alice","en",["SuperAdmin"])!.Data);
        Assert.Same(report,cache.Read("alice","fr",["SuperAdmin"]));
        Assert.Same(report,cache.Source("alice",["SuperAdmin"]));
        Assert.Null(cache.Read("alice","es",["SuperAdmin"]));
        var spanish=Traduction(source!,"es");
        Assert.Same(spanish,cache.AddTranslation("alice","es",["SuperAdmin"],source!,spanish));
        Assert.Same(spanish,cache.Read("alice","es",["SuperAdmin"]));
        Assert.Same(english,cache.Read("alice","en",["SuperAdmin"]));
    }

    [Fact]
    public void Traduction_ne_prolonge_pas_les_trente_minutes()
    {
        var clock=new Clock(); using var cache=new AdminReportCache(clock);
        var report=Report;
        cache.Save("alice","fr",["SuperAdmin"],report);
        clock.Now=clock.Now.AddMinutes(20);
        var english=Traduction(report,"en");
        Assert.Same(english,cache.AddTranslation("alice","en",["SuperAdmin"],report,english));
        clock.Now=clock.Now.AddMinutes(9);
        Assert.Same(english,cache.Read("alice","en",["SuperAdmin"]));
        clock.Now=clock.Now.AddMinutes(1);
        Assert.Null(cache.Read("alice","en",["SuperAdmin"]));
        Assert.Null(cache.Read("alice","fr",["SuperAdmin"]));
        Assert.Null(cache.Source("alice",["SuperAdmin"]));
    }

    [Fact]
    public void Nouvelle_generation_efface_les_traductions_et_refuse_l_ancien_original()
    {
        using var cache=new AdminReportCache(new Clock());
        var first=Report;
        cache.Save("alice","fr",["SuperAdmin"],first);
        var english=Traduction(first,"en");
        Assert.Same(english,cache.AddTranslation("alice","en",["SuperAdmin"],first,english));
        var second=Report with { GeneratedAt = first.GeneratedAt.AddMinutes(1) };
        cache.Save("alice","fr",["SuperAdmin"],second);
        Assert.Null(cache.Read("alice","en",["SuperAdmin"]));
        Assert.Same(second,cache.Source("alice",["SuperAdmin"]));
        // Une traduction de l'ancien rapport, terminée après la nouvelle génération, n'est pas conservée.
        Assert.Null(cache.AddTranslation("alice","es",["SuperAdmin"],first,Traduction(first,"es")));
        Assert.Null(cache.Read("alice","es",["SuperAdmin"]));
        Assert.Same(second,cache.Read("alice","fr",["SuperAdmin"]));
    }

    [Fact]
    public void Changement_de_roles_invalide_l_original_et_refuse_la_traduction()
    {
        using var cache=new AdminReportCache(new Clock());
        var report=Report;
        cache.Save("alice","fr",["SuperAdmin"],report);
        Assert.Null(cache.Source("alice",["AdminMateriel"]));
        Assert.Null(cache.AddTranslation("alice","en",["AdminMateriel"],report,Traduction(report,"en")));
        Assert.Null(cache.Read("alice","en",["AdminMateriel"]));

        cache.Save("bob","fr",["SuperAdmin"],report);
        Assert.Null(cache.AddTranslation("bob","en",["AdminMateriel"],report,Traduction(report,"en")));
        Assert.Null(cache.Read("bob","en",["SuperAdmin"]));
        Assert.Null(cache.Read("bob","en",["AdminMateriel"]));
    }

    [Fact]
    public void Premiere_traduction_enregistree_l_emporte()
    {
        using var cache=new AdminReportCache(new Clock());
        var report=Report;
        cache.Save("alice","fr",["SuperAdmin"],report);
        var first=Traduction(report,"en");
        var second=report with { Report = new("Autre bilan en",[],"Limites") };
        Assert.Same(first,cache.AddTranslation("alice","en",["SuperAdmin"],report,first));
        Assert.Same(first,cache.AddTranslation("alice","en",["SuperAdmin"],report,second));
        Assert.Same(first,cache.Read("alice","en",["SuperAdmin"]));
    }

    [Fact]
    public void Original_respecte_les_memes_filtres_que_la_lecture()
    {
        using var cache=new AdminReportCache(new Clock());
        var report=Report with { Data = Report.Data with { ComparisonMode = StatisticsComparisonMode.Custom } };
        cache.Save("alice","fr",["SuperAdmin"],report);
        Assert.Null(cache.Source("alice",["SuperAdmin"],from:new(2026,11,2)));
        Assert.Null(cache.Source("alice",["SuperAdmin"],to:new(2026,11,29)));
        Assert.Null(cache.Source("alice",["SuperAdmin"],period:StatisticsPeriod.Day));
        Assert.Null(cache.Source("alice",["SuperAdmin"],comparisonMode:StatisticsComparisonMode.None));
        Assert.Null(cache.Source("alice",["SuperAdmin"],comparisonMode:StatisticsComparisonMode.Custom,referenceFrom:new(2026,10,3),referenceTo:report.Data.PreviousTo));
        Assert.Same(report,cache.Source("alice",["SuperAdmin"],report.Data.From,report.Data.To,StatisticsPeriod.Week,
            StatisticsComparisonMode.Custom,report.Data.PreviousFrom,report.Data.PreviousTo));
        // Un filtre qui ne correspond pas ne supprime pas l'entrée.
        Assert.Same(report,cache.Source("alice",["SuperAdmin"]));
    }

    [Fact]
    public void Original_expire_avec_la_revue_du_jour()
    {
        var clock=new Clock { Now = new(2026,12,5,23,55,0,TimeSpan.Zero) };
        using var cache=new AdminReportCache(clock);
        var report=Report with { Data = Report.Data with { Today = new(new(2026,12,5), []) } };
        cache.Save("alice","fr",["SuperAdmin"],report);
        Assert.Same(report,cache.Source("alice",["SuperAdmin"]));
        clock.Now=clock.Now.AddMinutes(5);
        Assert.Null(cache.Source("alice",["SuperAdmin"]));
        Assert.Null(cache.AddTranslation("alice","en",["SuperAdmin"],report,Traduction(report,"en")));
    }
    [Fact]
    public void Echec_de_traduction_suspend_les_tentatives_une_minute_pour_cette_langue()
    {
        var clock=new Clock(); using var cache=new AdminReportCache(clock);
        var report=Report;
        cache.Save("alice","fr",["SuperAdmin"],report);
        Assert.False(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],report));
        cache.MarkTranslationFailed("alice","en",["SuperAdmin"],report);
        Assert.True(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],report));
        Assert.False(cache.RecentTranslationFailure("alice","es",["SuperAdmin"],report));
        Assert.False(cache.RecentTranslationFailure("bob","en",["SuperAdmin"],report));
        clock.Now=clock.Now.AddSeconds(59);
        Assert.True(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],report));
        // Après une minute, une nouvelle traduction est permise.
        clock.Now=clock.Now.AddSeconds(1);
        Assert.False(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],report));
        var english=Traduction(report,"en");
        Assert.Same(english,cache.AddTranslation("alice","en",["SuperAdmin"],report,english));
    }

    [Fact]
    public void Echec_de_traduction_efface_par_une_nouvelle_generation_et_ignore_pour_un_ancien_original()
    {
        using var cache=new AdminReportCache(new Clock());
        var first=Report;
        cache.Save("alice","fr",["SuperAdmin"],first);
        cache.MarkTranslationFailed("alice","en",["SuperAdmin"],first);
        var second=Report with { GeneratedAt = first.GeneratedAt.AddMinutes(1) };
        cache.Save("alice","fr",["SuperAdmin"],second);
        Assert.False(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],second));
        // Un échec sur l'ancien original, terminé après la nouvelle génération, n'est pas retenu.
        cache.MarkTranslationFailed("alice","es",["SuperAdmin"],first);
        Assert.False(cache.RecentTranslationFailure("alice","es",["SuperAdmin"],second));
        Assert.False(cache.RecentTranslationFailure("alice","es",["SuperAdmin"],first));
        // Rôles modifiés : l'échec n'est pas retenu et l'entrée est invalidée.
        cache.MarkTranslationFailed("alice","en",["AdminMateriel"],second);
        Assert.Null(cache.Source("alice",["SuperAdmin"]));
        Assert.False(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],second));
    }

    [Fact]
    public void Echec_de_traduction_ne_prolonge_pas_les_trente_minutes()
    {
        var clock=new Clock(); using var cache=new AdminReportCache(clock);
        var report=Report;
        cache.Save("alice","fr",["SuperAdmin"],report);
        clock.Now=clock.Now.AddMinutes(29.5);
        cache.MarkTranslationFailed("alice","en",["SuperAdmin"],report);
        Assert.True(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],report));
        clock.Now=clock.Now.AddMinutes(0.5);
        Assert.False(cache.RecentTranslationFailure("alice","en",["SuperAdmin"],report));
        Assert.Null(cache.Source("alice",["SuperAdmin"]));
        Assert.Null(cache.Read("alice","fr",["SuperAdmin"]));
    }
}
