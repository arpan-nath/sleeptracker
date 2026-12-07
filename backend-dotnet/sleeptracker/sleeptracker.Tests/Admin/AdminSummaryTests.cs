using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using System.Net;
using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Admin.Ai;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminSummaryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed class Writer : IAdminSummaryWriter
    {
        public AdminSummaryInput? Input;
        public Func<Task>? During;
        public async Task<AdminReportNarrative> WriteAsync(AdminSummaryInput input, CancellationToken ct)
        { Input=input; if(During is not null) await During(); return new("Bilan",[],"Limites"); }
    }
    // Rédacteur sensible à la langue de l'interface : la prose suit CultureInfo.CurrentUICulture, comme le vrai modèle.
    private sealed class CultureWriter : IAdminSummaryWriter
    {
        public readonly List<AdminSummaryInput> Inputs = [];
        public readonly List<string> Cultures = [];
        // Reçoit le numéro de l'appel (1 = génération) ; peut lever une exception ou modifier les rôles.
        public Func<int,Task>? During;
        public async Task<AdminReportNarrative> WriteAsync(AdminSummaryInput input, CancellationToken ct)
        {
            var culture = CultureInfo.CurrentUICulture.Name;
            Inputs.Add(input); Cultures.Add(culture);
            if (During is not null) await During(Inputs.Count);
            return new($"Bilan {culture}",
                (input.Sections ?? []).Select(s => new AdminReportSection(s.Key, $"Analyse {culture}", $"Attention {culture}")).ToArray(),
                $"Limites {culture}");
        }
    }
    private static async Task<T> InCulture<T>(string culture, Func<Task<T>> action)
    {
        var oldUi = CultureInfo.CurrentUICulture; var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            return await action();
        }
        finally { CultureInfo.CurrentUICulture = oldUi; CultureInfo.CurrentCulture = old; }
    }
    private static AdminSummaryService Service(IServiceScope scope, IAdminSummaryWriter writer)
        => new(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), writer, TimeProvider.System,
            scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(), scope.ServiceProvider.GetRequiredService<AdminReportCache>());

    [Fact]
    public async Task Changement_de_langue_traduit_le_rapport_sans_changer_les_chiffres()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var writer = new CultureWriter();
        var service = Service(scope, writer);
        var original = await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Week));
        Assert.Equal("Bilan fr", original.Report.Overview);
        var audits = await db.AuditLogs.CountAsync(a => a.PerformedByUserId == actor.Id);

        var english = await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default));
        Assert.NotNull(english);
        Assert.Equal("Bilan en", english.Report.Overview);
        Assert.Equal("Limites en", english.Report.Limitations);
        Assert.Same(original.Data, english.Data);
        Assert.Equal(original.GeneratedAt, english.GeneratedAt);
        Assert.Equal(StatisticsPeriod.Week, english.Period);
        // La traduction réutilise exactement les chiffres de la génération, sans nouveau calcul.
        Assert.Equal(2, writer.Inputs.Count);
        Assert.Same(writer.Inputs[0], writer.Inputs[1]);
        Assert.Equal(["fr", "en"], writer.Cultures);

        // Deuxième lecture en anglais : version conservée, aucun nouvel appel à l'IA.
        Assert.Same(english, await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Equal(2, writer.Inputs.Count);

        var spanish = await InCulture("es", () => service.LatestAsync(actor.Id, null, null, null, default));
        Assert.NotNull(spanish);
        Assert.Equal("Bilan es", spanish.Report.Overview);
        Assert.Same(original.Data, spanish.Data);
        Assert.Equal(original.GeneratedAt, spanish.GeneratedAt);
        Assert.Equal(3, writer.Inputs.Count);

        // Retour au français : l'original, sans appel.
        Assert.Same(original, await InCulture("fr", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Same(english, await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Equal(3, writer.Inputs.Count);

        // Les filtres s'appliquent aussi aux traductions ; aucune traduction pour une autre sélection.
        Assert.Null(await InCulture("en", () => service.LatestAsync(actor.Id, new(2026,1,2), null, null, default)));
        Assert.Null(await InCulture("en", () => service.LatestAsync(actor.Id, null, null, StatisticsPeriod.Day, default)));
        Assert.Equal(3, writer.Inputs.Count);
        // Une traduction n'est pas une génération : rien de plus dans le journal.
        Assert.Equal(audits, await db.AuditLogs.CountAsync(a => a.PerformedByUserId == actor.Id));
    }

    private sealed class MovingClock : TimeProvider
    {
        public DateTimeOffset Now = TimeProvider.System.GetUtcNow();
        public override DateTimeOffset GetUtcNow() => Now;
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IA_indisponible_pour_la_traduction_rend_le_rapport_d_origine(bool timeout)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var writer = new CultureWriter { During = call => call == 2
            ? throw (timeout ? new TimeoutException() : new InvalidOperationException("Rapport IA invalide."))
            : Task.CompletedTask };
        var service = Service(scope, writer);
        var original = await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        var fallback = await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default));
        Assert.Same(original, fallback);
        Assert.Equal(2, writer.Inputs.Count);
        // Dans la minute qui suit l'échec, l'IA n'est pas sollicitée de nouveau pour cette langue : le PDF relit le même rapport.
        Assert.Same(original, await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Same(original, await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Equal(2, writer.Inputs.Count);
        Assert.Same(original, await InCulture("fr", () => service.LatestAsync(actor.Id, null, null, null, default)));
        // L'échec ne vaut que pour sa langue, et les filtres restent appliqués.
        Assert.Null(await InCulture("en", () => service.LatestAsync(actor.Id, null, null, StatisticsPeriod.Week, default)));
        Assert.Equal("Bilan es", (await InCulture("es", () => service.LatestAsync(actor.Id, null, null, null, default)))!.Report.Overview);
        Assert.Equal(3, writer.Inputs.Count);
    }

    [Fact]
    public async Task Nouvelle_tentative_de_traduction_apres_une_minute()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var clock = new MovingClock();
        using var cache = new AdminReportCache(clock);
        var writer = new CultureWriter { During = call => call == 2 ? throw new TimeoutException() : Task.CompletedTask };
        var service = new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), writer, clock,
            scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(), cache);
        var original = await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        Assert.Same(original, await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        clock.Now = clock.Now.AddSeconds(59);
        Assert.Same(original, await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Equal(2, writer.Inputs.Count);
        clock.Now = clock.Now.AddSeconds(1);
        var english = await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default));
        Assert.Equal("Bilan en", english!.Report.Overview);
        Assert.Same(original.Data, english.Data);
        Assert.Equal(3, writer.Inputs.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Changement_de_droits_pendant_une_traduction_en_echec_ne_rend_rien(bool suspension)
    {
        await TestAccounts.CreateAsync(factory, "AdminArticle");
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var writer = new CultureWriter();
        writer.During = async call =>
        {
            if (call != 2) return;
            if (suspension)
            {
                var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                (await database.Users.FindAsync(actor.Id))!.Status = AccountStatus.Suspended;
                await database.SaveChangesAsync();
            }
            else
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
                Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(actor.Id))!, "AdminArticle")).Succeeded);
            }
            throw new TimeoutException();
        };
        var service = Service(scope, writer);
        await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        if (suspension)
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        else
        {
            Assert.Null(await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
            Assert.Null(await InCulture("fr", () => service.LatestAsync(actor.Id, null, null, null, default)));
        }
        Assert.Equal(2, writer.Inputs.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nouvelle_generation_pendant_la_traduction_rend_le_nouveau_rapport(bool aiFails)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<AdminReportCache>();
        AdminSummaryResult? replacement = null;
        var writer = new CultureWriter();
        writer.During = call =>
        {
            if (call != 2) return Task.CompletedTask;
            // Une génération lancée depuis un autre onglet remplace l'original pendant la traduction.
            var first = cache.Source(actor.Id, ["SuperAdmin"])!;
            replacement = first with { Report = new("Nouveau bilan", [], "Limites"), GeneratedAt = first.GeneratedAt.AddSeconds(1) };
            cache.Save(actor.Id, "fr", ["SuperAdmin"], replacement);
            return aiFails ? throw new TimeoutException() : Task.CompletedTask;
        };
        var service = Service(scope, writer);
        await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        var result = await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default));
        Assert.NotNull(replacement);
        Assert.Same(replacement, result);
        Assert.Equal(2, writer.Inputs.Count);
        Assert.Null(cache.Read(actor.Id, "en", ["SuperAdmin"]));
        // L'échec éventuel concernait l'ancien original : le nouveau rapport peut être traduit.
        Assert.False(cache.RecentTranslationFailure(actor.Id, "en", ["SuperAdmin"], replacement));
    }

    [Fact]
    public async Task Annulation_pendant_la_traduction_se_propage()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var writer = new CultureWriter { During = call => call == 2 ? throw new OperationCanceledException() : Task.CompletedTask };
        var service = Service(scope, writer);
        var original = await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Equal(2, writer.Inputs.Count);
        Assert.Same(original, await InCulture("fr", () => service.LatestAsync(actor.Id, null, null, null, default)));
    }

    [Fact]
    public async Task Telechargement_du_rapport_traduit_est_journalise()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var writer = new CultureWriter();
        var service = Service(scope, writer);
        var original = await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        var english = await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default));
        Assert.NotNull(english);
        Assert.True(await InCulture("en", () => service.RecordDownloadAsync(actor.Id, english, default)));
        // En anglais, le rapport servi est la traduction : l'original français n'est pas celui affiché.
        Assert.False(await InCulture("en", () => service.RecordDownloadAsync(actor.Id, original, default)));
        Assert.True(await InCulture("fr", () => service.RecordDownloadAsync(actor.Id, original, default)));
        Assert.Equal(2, writer.Inputs.Count);
        var traces = await db.AuditLogs.Where(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.DownloadAdminReport).ToListAsync();
        Assert.Equal(2, traces.Count);
        Assert.All(traces, t => Assert.DoesNotContain("Bilan", t.Details!));
    }

    [Fact]
    public async Task Changement_de_roles_pendant_la_traduction_ne_rend_ni_ne_conserve_rien()
    {
        await TestAccounts.CreateAsync(factory, "AdminArticle");
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var writer = new CultureWriter();
        writer.During = async call =>
        {
            if (call != 2) return;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(actor.Id))!, "AdminArticle")).Succeeded);
        };
        var service = Service(scope, writer);
        await InCulture("fr", () => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        Assert.Null(await InCulture("en", () => service.LatestAsync(actor.Id, null, null, null, default)));
        Assert.Equal(2, writer.Inputs.Count);
        var cache = scope.ServiceProvider.GetRequiredService<AdminReportCache>();
        Assert.Null(cache.Read(actor.Id, "en", ["SuperAdmin"]));
        Assert.Null(cache.Read(actor.Id, "en", ["AdminArticle", "SuperAdmin"]));
        Assert.Null(await InCulture("fr", () => service.LatestAsync(actor.Id, null, null, null, default)));
    }

    private sealed class CaptureFictitiousResponse(string culture) : DelegatingHandler(new HttpClientHandler())
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = await base.SendAsync(request, ct);
            if (Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_ADMIN_OLLAMA_OUTPUT") is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
                await File.WriteAllTextAsync(Path.Combine(folder, $"request-{culture}.json"), await request.Content!.ReadAsStringAsync(ct), ct);
                await File.WriteAllTextAsync(Path.Combine(folder, $"response-{culture}.json"), await response.Content.ReadAsStringAsync(ct), ct);
            }
            return response;
        }
    }
    [Fact]
    public async Task Mode_sans_comparaison_conserve_les_observations_sans_reference_ia()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var writer = new Writer();
        var service = new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), writer, TimeProvider.System,
            scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(), scope.ServiceProvider.GetRequiredService<AdminReportCache>());
        var result = await service.GenerateAsync(actor.Id,new(2026,1,1),new(2026,1,31),StatisticsPeriod.Day,comparisonMode:StatisticsComparisonMode.None);
        Assert.Equal(StatisticsComparisonMode.None, result.Data.ComparisonMode);
        Assert.NotEmpty(result.Data.Metrics);
        Assert.All(result.Data.Metrics, m => Assert.Null(m.Previous));
        Assert.Contains("Comparison disabled", JsonSerializer.Serialize(LocalAdminSummaryWriter.Evidence(result.Data)));
    }

    [Fact]
    public void Synthese_du_jour_exige_les_chiffres_fournis_et_accepte_sa_date()
    {
        var today = new AdminTodayReview(new(2026,12,5), [new("applications",24,12)]);
        var input = Input with { Today = today };
        Assert.True(LocalAdminSummaryWriter.KnownFigures("2026-12-05 : 24 candidatures, 12 jours.", input));
        Assert.True(LocalAdminSummaryWriter.CoversToday("24 candidatures, 12 jours.", today));
        Assert.False(LocalAdminSummaryWriter.CoversToday("2026-12-05", today));
        Assert.False(LocalAdminSummaryWriter.CoversToday("Aucun élément.", today));
        Assert.False(LocalAdminSummaryWriter.KnownFigures("25 candidatures.", input));
    }

    private sealed class TodayClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2030, 6, 15, 12, 0, 0, TimeSpan.Zero);
    }
    [Fact]
    public async Task Revue_du_jour_independante_de_la_periode_et_limitee_aux_droits()
    {
        var actor = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        var material = await TestAccounts.CreateAsync(factory, "AdminMateriel");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = new TodayClock().GetUtcNow().UtcDateTime;
        db.WriterApplications.Add(new WriterApplication { UserId = actor.Id, Status = sleeptracker.Enums.WriterApplicationStatus.Pending,
            SubmittedAt = now.AddDays(-10), Motivation = "CONTENU_PRIVE_NE_PAS_TRANSMETTRE" });
        db.AuditLogs.AddRange(
            new AuditLog { Action = sleeptracker.Enums.AuditAction.DeleteAccount, Category = sleeptracker.Enums.AuditCategory.UserManagement, CreatedAt = now.AddHours(-1) },
            new AuditLog { Action = sleeptracker.Enums.AuditAction.DeleteAccount, Category = sleeptracker.Enums.AuditCategory.UserManagement, CreatedAt = now.AddDays(-1) },
            new AuditLog { Action = sleeptracker.Enums.AuditAction.DeleteAccount, Category = sleeptracker.Enums.AuditCategory.UserManagement, CreatedAt = now.AddHours(1) },
            new AuditLog { Action = sleeptracker.Enums.AuditAction.DeleteArticle, Category = sleeptracker.Enums.AuditCategory.Article, CreatedAt = now.AddHours(-1) });
        await db.SaveChangesAsync();
        var writer = new Writer();
        var service = new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(), db, writer,
            new TodayClock(), scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(), scope.ServiceProvider.GetRequiredService<AdminReportCache>());
        var result = await service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day);
        Assert.Equal(new DateOnly(2030,6,15), result.Data.Today!.Date);
        Assert.Equal(1, result.Data.Today.Items.Single(i => i.Key == "deletion").Count);
        Assert.True(result.Data.Today.Items.Single(i => i.Key == "applications").OldestPendingDays >= 10);
        Assert.DoesNotContain(result.Data.Today.Items, i => i.Key == "articles");
        Assert.DoesNotContain("CONTENU_PRIVE", JsonSerializer.Serialize(writer.Input));
        var limited = await service.GenerateAsync(material.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day);
        Assert.Empty(limited.Data.Today!.Items);
    }

    [Theory]
    [InlineData("AdminMateriel",0)]
    [InlineData("SuperAdmin",5)]
    [InlineData("AdminUtilisateur",3)]
    [InlineData("AdminArticle",1)]
    [InlineData("GestionnaireAdministrateur",2)]
    public async Task Transmet_uniquement_les_indicateurs_du_role(string role,int count)
    {
        var actor=await TestAccounts.CreateAsync(factory,role);
        using var scope=factory.Services.CreateScope();
        var writer=new Writer();
        var service=new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),writer,TimeProvider.System,scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(),scope.ServiceProvider.GetRequiredService<AdminReportCache>());
        var result=await service.GenerateAsync(actor.Id,new(2026,1,1),new(2026,1,31),StatisticsPeriod.Day);
        Assert.Equal(count,writer.Input!.Metrics.Count);
        var expectedSections = role switch {
            "SuperAdmin" => new[] { "accounts", "reports", "credits", "articles", "equipment" },
            "AdminUtilisateur" => ["accounts", "reports"],
            "AdminArticle" => ["articles"],
            "AdminMateriel" => ["equipment"],
            _ => ["accounts"]
        };
        Assert.Equal(expectedSections, writer.Input.Sections!.Select(s => s.Key));
        Assert.Equal(writer.Input,result.Data);
        Assert.Equal(result, await service.LatestAsync(actor.Id,null,null,null,default));
        var auditDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var trace = Assert.Single(await auditDb.AuditLogs.Where(a => a.PerformedByUserId == actor.Id
            && a.Action == AuditAction.GenerateAdminReport).ToListAsync());
        Assert.Equal(AuditCategory.Report, trace.Category);
        Assert.Equal(result.GeneratedAt, trace.CreatedAt);
        using var details = JsonDocument.Parse(trace.Details!);
        Assert.Equal("2026-01-01", details.RootElement.GetProperty("From").GetString());
        Assert.Equal("Previous", details.RootElement.GetProperty("ComparisonMode").GetString());
        Assert.Equal("2025-12-01", details.RootElement.GetProperty("ReferenceFrom").GetString());
        Assert.DoesNotContain("Bilan", trace.Details!);
        Assert.Equal("routine", AdminAuditFormatter.Importance(trace.Action));
        if (role == "AdminMateriel")
        {
            var database=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await database.Users.FindAsync(actor.Id))!.Status=sleeptracker.Enums.AccountStatus.Suspended;
            await database.SaveChangesAsync();
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.LatestAsync(actor.Id,null,null,null,default));
        }
        if(role!="SuperAdmin") Assert.DoesNotContain(writer.Input.Metrics,m=>m.Label=="Credits sold");
        Assert.DoesNotContain(actor.Id,JsonSerializer.Serialize(writer.Input));
        Assert.DoesNotContain(actor.Email!,JsonSerializer.Serialize(writer.Input));
    }
    [Theory]
    [InlineData("User")]
    [InlineData("Redacteur")]
    public async Task Aucun_appel_ia_sans_statistiques_autorisees(string role)
    {
        var actor=await TestAccounts.CreateAsync(factory,role);
        using var scope=factory.Services.CreateScope();var writer=new Writer();
        var service=new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),writer,TimeProvider.System,scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(),scope.ServiceProvider.GetRequiredService<AdminReportCache>());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GenerateAsync(actor.Id,new(2026,1,1),new(2026,1,31),StatisticsPeriod.Day));
        Assert.Null(writer.Input);
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AuditLogs
            .AnyAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.GenerateAdminReport));
    }
    [Fact]
    public async Task Retrait_de_role_pendant_generation_interdit_la_reponse()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var scope=factory.Services.CreateScope();var writer=new Writer();
        writer.During=async()=>{
            var users=scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.RemoveFromRoleAsync((await users.FindByIdAsync(actor.Id))!,"SuperAdmin")).Succeeded);
        };
        var service=new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),writer,TimeProvider.System,scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(),scope.ServiceProvider.GetRequiredService<AdminReportCache>());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GenerateAsync(actor.Id,new(2026,1,1),new(2026,1,31),StatisticsPeriod.Day));
    }
    [Fact]
    public async Task Echec_ia_ne_journalise_pas_une_generation_reussie()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var writer = new Writer { During = () => throw new TimeoutException() };
        var service = new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            db, writer, TimeProvider.System, scope.ServiceProvider.GetRequiredService<IAdminOverviewService>(),
            scope.ServiceProvider.GetRequiredService<AdminReportCache>());
        await Assert.ThrowsAsync<TimeoutException>(() => service.GenerateAsync(actor.Id, new(2026,1,1), new(2026,1,31), StatisticsPeriod.Day));
        Assert.False(await db.AuditLogs.AnyAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.GenerateAdminReport));
        Assert.Null(await service.LatestAsync(actor.Id,null,null,null,default));
    }

    [SkippableTheory]
    [InlineData("fr")]
    [InlineData("en")]
    [InlineData("es")]
    public async Task Ollama_local_produit_une_synthese_sur_des_agregats_fictifs(string culture)
    {
        Skip.If(Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_ADMIN_OLLAMA") != "1", "Ollama local requis, essai explicite seulement.");
        using var client = new HttpClient(new CaptureFictitiousResponse(culture)) { Timeout = Timeout.InfiniteTimeSpan };
        var writer = new LocalAdminSummaryWriter(client, Options.Create(new LocalAiOptions { Provider="Ollama" }));
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
        try
        {
            var summary = await writer.WriteAsync(Input with { Today = new(new(2026,12,5), [new("applications",24,12)]) }, default);
            Assert.False(string.IsNullOrWhiteSpace(summary.TodaySummary));
            if (Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_ADMIN_OLLAMA_OUTPUT") is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
                await File.WriteAllTextAsync(Path.Combine(folder, $"today-{culture}.json"), JsonSerializer.Serialize(summary));
            }
            Assert.NotEmpty(summary.Overview);
            Assert.Single(summary.Sections);
            Assert.NotEmpty(summary.Sections[0].Assessment);
        }
        finally { System.Globalization.CultureInfo.CurrentUICulture = previous; }
    }
    [SkippableFact]
    public async Task Ollama_local_produit_une_synthese_complete_sur_une_periode_partielle()
    {
        Skip.If(Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_ADMIN_OLLAMA") != "1", "Ollama local requis, essai explicite seulement.");
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var writer = new LocalAdminSummaryWriter(client, Options.Create(new LocalAiOptions { Provider="Ollama" }));
        var input = Input with {
            Metrics = [new("Registered accounts",120,100,false,true), new("Completed reports",80,70,false,true),
                new("Credits sold",3450,2100,false,true), new("Article views",7888,6200,false,true)],
            Sections = [new("accounts",[new("All registered accounts",200),new("Pending writer applications",24)]),
                new("reports",[new("All completed reports",900)]), new("credits",[new("All purchased credits",12000)]),
                new("articles",[new("Pending articles",8),new("Published articles",45)]),
                new("equipment",[new("Catalog products",16),new("All affiliate clicks",2500)])]
        };
        var report = await writer.WriteAsync(input, default);
        Assert.Equal(input.Sections.Select(s=>s.Key).Order(), report.Sections.Select(s=>s.Key).Order());
        Assert.All(report.Sections,s=>Assert.NotEmpty(s.Assessment));
    }
    [Fact]
    public async Task Annulation_appelant_et_timeout_restent_distincts()
    {
        using var handler=new Handler(async(_,ct)=>{ await Task.Delay(Timeout.Infinite,ct); return new(HttpStatusCode.OK); });
        using var client=new HttpClient(handler){Timeout=Timeout.InfiniteTimeSpan};
        var writer=new LocalAdminSummaryWriter(client,Options.Create(new LocalAiOptions {Provider="Ollama",TimeoutSeconds=1}));
        await Assert.ThrowsAsync<TimeoutException>(()=>writer.WriteAsync(Input,default));
        using var cancellation=new CancellationTokenSource();cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>writer.WriteAsync(Input,cancellation.Token));
    }

    private static AdminSummaryInput Input => new(new(2026,1,1),new(2026,1,31),new(2025,12,1),new(2025,12,31),
        [new("Registered accounts",12,10,true,true)], [new("accounts",[new("All registered accounts",200),new("Pending writer applications",24)])]);
    private sealed class Handler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> send) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>send(request,ct); }

    [Theory]
    [InlineData("12 comptes, une hausse de 20%.","accounts",true)]
    [InlineData("Du 2026-01-01 au 2026-01-31 : 12 comptes.","accounts",true)]
    [InlineData("200 comptes au total, 24 candidatures en attente.","accounts",true)]
    [InlineData("Au 2030-01-01 : 12 comptes.","accounts",false)]
    [InlineData("999 comptes.","accounts",false)]
    [InlineData("<script>12</script>","accounts",false)]
    [InlineData("","accounts",false)]
    [InlineData("12 comptes","equipment",false)]
    public async Task Contrat_ollama_et_reponses_invalides(string assessment,string key,bool valid)
    {
        var content=JsonSerializer.Serialize(new { overview="Bilan disponible.",sections=new[]{new {key,assessment,attention="Examiner les candidatures."}},limitations="Aucune causalité démontrée." });
        using var handler=new Handler(async(request,ct)=>{
            using var json=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root=json.RootElement;
            Assert.False(root.TryGetProperty("tools",out _));
            Assert.False(root.GetProperty("stream").GetBoolean());
            using var data=JsonDocument.Parse(root.GetProperty("messages")[1].GetProperty("content").GetString()!);
            Assert.Equal(new[]{"language","evidence","todayReview"},data.RootElement.EnumerateObject().Select(p=>p.Name));
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new {done=true,done_reason="stop",message=new {content}}))};
        });
        using var http=new HttpClient(handler);
        var writer=new LocalAdminSummaryWriter(http,Options.Create(new LocalAiOptions {Provider="Ollama"}));
        if(valid) Assert.Equal(assessment,(await writer.WriteAsync(Input,default)).Sections[0].Assessment);
        else await Assert.ThrowsAsync<InvalidOperationException>(()=>writer.WriteAsync(Input,default));
    }
    [Fact]
    public void Periode_partielle_ne_transmet_aucun_total_precedent_au_modele()
    {
        var input = Input with { Metrics = [new("Registered accounts",12,987654,false,true)] };
        var evidence = JsonSerializer.Serialize(LocalAdminSummaryWriter.Evidence(input));
        Assert.DoesNotContain("987654",evidence);
        Assert.False(LocalAdminSummaryWriter.KnownFigures("987654",input));
        Assert.Contains("Comparison unavailable",evidence);
        Assert.Contains("12",evidence);
    }
    [Fact]
    public async Task Fournisseur_desactive_ne_contacte_pas_ollama()
    {
        using var handler=new Handler((_,_)=>throw new Exception("Aucun appel attendu"));
        using var http=new HttpClient(handler);
        var writer=new LocalAdminSummaryWriter(http,Options.Create(new LocalAiOptions {Provider="Disabled"}));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>writer.WriteAsync(Input,default));
    }
}
