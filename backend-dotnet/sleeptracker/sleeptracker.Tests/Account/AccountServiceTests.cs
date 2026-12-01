// Profil, export et suppression du compte (issue #32) : la suppression retire les données personnelles en cascade et
// anonymise commandes, transactions et journaux d'audit ; l'export ne contient que les données de l'utilisateur ;
// un nouvel objectif d'heures recalcule les scores.
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Account;
using sleeptracker.DTOs.Scoring;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Account;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Scoring;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Account;

public sealed class AccountServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Day = new(2026, 11, 10);

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly string storageDirectory = Path.Combine(Path.GetTempPath(), "st-account-" + Guid.NewGuid().ToString("N"));
    private readonly FileReportStorage storage;
    private readonly Scores scores = new();
    private readonly AccountService service;

    public AccountServiceTests()
    {
        connection.Open();
        db = NewContext();
        db.Database.EnsureCreated();
        db.Users.AddRange(User("alice"), User("bob"));
        db.SaveChanges();
        storage = new FileReportStorage(Options.Create(new ReportOptions { StorageDirectory = storageDirectory }), new Host());
        service = new AccountService(db, scores, storage, new Clock(), NullLogger<AccountService>.Instance);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
        if (Directory.Exists(storageDirectory)) Directory.Delete(storageDirectory, recursive: true);
    }

    // ---------- Suppression ----------

    [Fact]
    public async Task Suppression_retire_les_donnees_personnelles_et_anonymise_le_reste()
    {
        var pdf = await AddEverythingAsync("alice");
        await AddEverythingAsync("bob");

        var status = await service.DeleteAsync("alice");

        Assert.Equal(AccountDeletionStatus.Deleted, status);
        await using var check = NewContext();
        Assert.False(await check.Users.AnyAsync(u => u.Id == "alice"));
        Assert.False(await check.SleepEntries.AnyAsync(e => e.UserId == "alice"));
        Assert.False(await check.HabitEntries.AnyAsync(e => e.UserId == "alice"));
        Assert.False(await check.SleepScores.AnyAsync(e => e.UserId == "alice"));
        Assert.False(await check.UserExperiments.AnyAsync(x => x.UserId == "alice"));
        Assert.False(await check.Reports.AnyAsync(e => e.UserId == "alice"));
        Assert.False(await check.AccountActivityDays.AnyAsync(a => a.UserId == "alice"));
        Assert.True(await check.AccountActivityDays.AnyAsync(a => a.UserId == "bob"));
        Assert.False(await check.UserPreferences.AnyAsync(e => e.UserId == "alice"));
        Assert.False(await check.ArticleComments.AnyAsync(e => e.UserId == "alice"));
        Assert.False(await check.EquipmentLikes.AnyAsync(e => e.UserId == "alice"));
        Assert.False(File.Exists(Path.Combine(storageDirectory, pdf)));
        // Comptabilité et historique : gardés, sans lien vers la personne
        Assert.Equal(2, await check.CreditTransactions.CountAsync(t => t.UserId == null && t.ReferenceId == "alice-ref"));
        Assert.Equal(1, await check.Orders.CountAsync(o => o.UserId == null && o.StripeSessionId == "cs_test_alice"));
        Assert.Equal(1, await check.AuditLogs.CountAsync(a => a.Details == "alice-audit" && a.PerformedByUserId == null && a.AffectedUserId == null));
        Assert.Equal(1, await check.AuditLogs.CountAsync(a => a.Action == AuditAction.DeleteAccount && a.PerformedByUserId == null));
        // Les données de Bob ne bougent pas
        Assert.Equal(1, await check.SleepEntries.CountAsync(e => e.UserId == "bob"));
        Assert.Equal(1, await check.UserExperiments.CountAsync(x => x.UserId == "bob"));
        Assert.Equal(2, await check.CreditTransactions.CountAsync(t => t.UserId == "bob"));
        Assert.Equal(1, await check.AuditLogs.CountAsync(a => a.PerformedByUserId == "bob"));
    }

    [Fact]
    public async Task Un_auteur_d_articles_n_est_pas_supprime()
    {
        await AddEverythingAsync("alice");
        db.Articles.Add(new Article { AuthorUserId = "alice", Title = "Mon article", Slug = "mon-article", TypeId = 1,
            Summary = "Résumé", Body = "Texte" });
        await db.SaveChangesAsync();

        var status = await service.DeleteAsync("alice");

        Assert.Equal(AccountDeletionStatus.ArticleAuthor, status);
        await using var check = NewContext();
        Assert.True(await check.Users.AnyAsync(u => u.Id == "alice"));
        Assert.True(await check.SleepEntries.AnyAsync(e => e.UserId == "alice"));
        Assert.Equal(2, await check.CreditTransactions.CountAsync(t => t.UserId == "alice"));
    }

    [Fact]
    public async Task Compte_inexistant()
    {
        Assert.Equal(AccountDeletionStatus.NotFound, await service.DeleteAsync("inconnu"));
        Assert.Null(await service.ExportAsync("inconnu"));
        Assert.Null(await service.GetProfileAsync("inconnu"));
    }

    // ---------- Export ----------

    [Fact]
    public async Task Export_contient_toutes_les_donnees_de_l_utilisateur_et_seulement_les_siennes()
    {
        await AddEverythingAsync("alice");
        await AddEverythingAsync("bob");

        var file = await service.ExportAsync("alice");

        Assert.NotNull(file);
        Assert.Equal("sleeptrack-mes-donnees-2026-11-20.json", file.FileName);
        var text = Encoding.UTF8.GetString(file.Content);
        Assert.Contains("note-de-alice", text);
        Assert.DoesNotContain("bob", text);
        var json = JsonDocument.Parse(file.Content).RootElement;
        Assert.Equal("alice@test.local", json.GetProperty("account").GetProperty("email").GetString());
        foreach (var section in new[] { "sleepEntries", "habitEntries", "sleepScores", "reports", "creditTransactions",
                     "activityDays", "orders", "articleComments", "articleLikes", "equipmentComments", "equipmentLikes" })
            Assert.True(json.GetProperty(section).GetArrayLength() >= 1, section);
        Assert.Equal("fr", json.GetProperty("preferences").GetProperty("preferredLanguage").GetString());
        Assert.Equal(82, json.GetProperty("reports")[0].GetProperty("scores").GetProperty("averageScore").GetInt32());
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == AuditAction.ExportUserData && a.PerformedByUserId == "alice"));
    }

    [Fact]
    public async Task Export_contient_l_experience_personnelle()
    {
        // #56 : l'expérience retenue (en cours ou la dernière) fait partie des données de l'utilisateur
        db.UserExperiments.Add(new UserExperiment { UserId = "alice", ExperimentKey = "no-screens", StartDate = new(2026, 11, 10),
            StoppedOn = new(2026, 11, 12), CreatedAt = Now.AddDays(-10) });
        await db.SaveChangesAsync();

        var json = JsonDocument.Parse((await service.ExportAsync("alice"))!.Content).RootElement.GetProperty("experiment");
        Assert.Equal("no-screens", json.GetProperty("key").GetString());
        Assert.Equal("2026-11-12", json.GetProperty("stoppedOn").GetString());

        // Sans expérience (bob) : null, et jamais celle d'un autre utilisateur
        var other = JsonDocument.Parse((await service.ExportAsync("bob"))!.Content).RootElement.GetProperty("experiment");
        Assert.Equal(JsonValueKind.Null, other.ValueKind);
    }

    [Fact]
    public async Task Export_contient_toutes_les_candidatures_de_redacteur()
    {
        // #65 : plusieurs candidatures par compte (refus puis nouvelle candidature) ; l'export ne doit pas échouer
        db.WriterApplications.Add(new WriterApplication { UserId = "alice", Motivation = "premiere", Status = WriterApplicationStatus.Rejected,
            SubmittedAt = Now.AddDays(-30), DecidedAt = Now.AddDays(-20), RejectionReason = "motif" });
        db.WriterApplications.Add(new WriterApplication { UserId = "alice", Motivation = "deuxieme", Status = WriterApplicationStatus.Pending, SubmittedAt = Now.AddDays(-1) });
        await db.SaveChangesAsync();

        var json = JsonDocument.Parse((await service.ExportAsync("alice"))!.Content).RootElement.GetProperty("writerApplications");

        Assert.Equal(2, json.GetArrayLength());
        Assert.Equal("premiere", json[0].GetProperty("motivation").GetString());
        Assert.Equal("Pending", json[1].GetProperty("status").GetString());
    }

    // ---------- Profil ----------

    [Fact]
    public async Task Profil_enregistre_et_nouvel_objectif_recalcule_les_scores()
    {
        var result = await service.UpdateProfileAsync("alice",
            new UpdateProfileCommand(new DateOnly(1990, 5, 1), "Europe/Paris", 7.5m, "  Me coucher plus tôt  ", "es"));

        Assert.Equal(ProfileSaveStatus.Saved, result.Status);
        var profile = await service.GetProfileAsync("alice");
        Assert.Equal(new ProfileDto("alice@test.local", new DateOnly(1990, 5, 1), "Europe/Paris", 7.5m, "Me coucher plus tôt", "es"), profile);
        Assert.Equal(["alice"], scores.Recalculated);

        await service.UpdateProfileAsync("alice",
            new UpdateProfileCommand(new DateOnly(1990, 5, 1), "America/Toronto", 7.5m, "Autre objectif", "fr"));
        Assert.Single(scores.Recalculated); // même objectif d'heures : aucun recalcul
    }

    [Theory]
    [InlineData("2030-01-01", "Europe/Paris", 8, "Objectif", "fr", "DateOfBirth")]
    [InlineData("1990-01-01", "Mars/Olympus", 8, "Objectif", "fr", "Timezone")]
    [InlineData("1990-01-01", "Europe/Paris", 13, "Objectif", "fr", "TargetSleepHours")]
    [InlineData("1990-01-01", "Europe/Paris", 7.25, "Objectif", "fr", "TargetSleepHours")]
    [InlineData("1990-01-01", "Europe/Paris", 8, " ", "fr", "Goal")]
    [InlineData("1990-01-01", "Europe/Paris", 8, "Objectif", "de", "PreferredLanguage")]
    public async Task Profil_invalide_n_est_pas_enregistre(string birth, string zone, double hours, string goal, string language, string field)
    {
        var result = await service.UpdateProfileAsync("alice",
            new UpdateProfileCommand(DateOnly.Parse(birth), zone, (decimal)hours, goal, language));

        Assert.Equal(ProfileSaveStatus.InvalidInput, result.Status);
        Assert.Contains(result.Errors, e => e.Field == field);
        Assert.Equal("America/Toronto", (await service.GetProfileAsync("alice"))!.Timezone);
        Assert.Empty(scores.Recalculated);
    }

    // ---------- Outils ----------

    private ApplicationDbContext NewContext() =>
        new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private static AppUser User(string id) => new()
    {
        Id = id, UserName = $"{id}@test.local", Email = $"{id}@test.local", Timezone = "America/Toronto",
        TargetSleepHours = 8, Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1), CreatedAt = Now,
        UserPreference = new UserPreference { PreferredLanguage = "fr", AutomaticTheme = true }
    };

    /// <summary>Une donnée de chaque sorte pour l'utilisateur ; retourne le nom du PDF de son rapport.</summary>
    private async Task<string> AddEverythingAsync(string userId)
    {
        if (!await db.Articles.AnyAsync(a => a.Slug == "article-commun"))
        {
            db.Users.Add(new AppUser { Id = "auteur", UserName = "auteur@test.local", Email = "auteur@test.local",
                Timezone = "UTC", TargetSleepHours = 8, Goal = "Test" });
            db.Articles.Add(new Article { AuthorUserId = "auteur", Title = "Article", Slug = "article-commun", TypeId = 1,
                Summary = "Résumé", Body = "Texte" });
            db.Equipment.Add(new Models.Equipment { Name = "Masque", Description = "Masque", AffiliateUrl = "https://exemple.com", CategoryId = 1 });
            await db.SaveChangesAsync();
        }
        var article = await db.Articles.Where(a => a.Slug == "article-commun").Select(a => a.Id).SingleAsync();
        var equipment = await db.Equipment.Select(e => e.Id).FirstAsync();
        var pdf = await storage.SaveAsync(0, "%PDF-1.4 test"u8.ToArray());

        db.SleepEntries.Add(new SleepEntry { UserId = userId, Date = Day, Bedtime = new(23, 0), WakeTime = new(7, 0),
            SleepOnsetMinutes = 10, Awakenings = 1, QualityRating = 7, RefreshmentRating = 7, Notes = $"note-de-{userId}", CreatedAt = Now });
        db.HabitEntries.Add(new HabitEntry { UserId = userId, Date = Day, StressLevel = 3 });
        db.SleepScores.Add(new SleepScore { UserId = userId, Date = Day, TotalScore = 80, DurationScore = 35, QualityScore = 25,
            RoutineScore = 20, ComponentsJson = "{\"version\":\"v0\"}" });
        db.Reports.Add(new Report { UserId = userId, DateRangeStart = Day, DateRangeEnd = Day, CreatedAt = Now, PdfPath = pdf,
            ScoresJson = "{\"averageScore\":82}", RecommendationsJson = "{\"summary\":\"Résumé\"}" });
        db.CreditTransactions.AddRange(
            new CreditTransaction { UserId = userId, Type = CreditTransactionType.FreeGrant, Amount = 10, Balance = 10, ReferenceId = $"{userId}-ref", CreatedAt = Now },
            new CreditTransaction { UserId = userId, Type = CreditTransactionType.Spend, Amount = -1, Balance = 9, ReferenceId = $"{userId}-ref", CreatedAt = Now });
        db.Orders.Add(new Order { UserId = userId, StripeSessionId = $"cs_test_{userId}", AmountUsd = 10, CreditsGranted = 30,
            Status = OrderStatus.Completed, CreatedAt = Now });
        db.AuditLogs.Add(new AuditLog { PerformedByUserId = userId, AffectedUserId = userId, Action = AuditAction.Login,
            Category = AuditCategory.Authentication, Details = $"{userId}-audit", CreatedAt = Now });
        db.ArticleComments.Add(new ArticleComment { UserId = userId, ArticleId = article, Content = $"commentaire de {userId}", CreatedAt = Now });
        db.ArticleLikes.Add(new ArticleLike { UserId = userId, ArticleId = article, CreatedAt = Now });
        db.EquipmentComments.Add(new EquipmentComment { UserId = userId, EquipmentId = equipment, Content = "Bien", CreatedAt = Now });
        db.AccountActivityDays.Add(new() { UserId = userId, Date = DateOnly.FromDateTime(Now) });
        db.UserExperiments.Add(new UserExperiment { UserId = userId, ExperimentKey = "no-screens", StartDate = Day, CreatedAt = Now });
        db.EquipmentLikes.Add(new EquipmentLike { UserId = userId, EquipmentId = equipment, CreatedAt = Now });
        await db.SaveChangesAsync();
        return pdf;
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "sleeptracker";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Scores : ISleepScoreService
    {
        public List<string> Recalculated { get; } = [];
        public Task<SleepScoreDto?> ComputeAndSaveAsync(string userId, DateOnly date, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<int> RecalculateAllAsync(string userId, CancellationToken cancellationToken = default)
        {
            Recalculated.Add(userId);
            return Task.FromResult(0);
        }
        public Task<IReadOnlyList<SleepScoreDto>> GetScoresAsync(string userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
