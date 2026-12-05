using System.Security.Claims;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Admin;

public sealed class AdminOverviewTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminOverviewService service;
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    }

    public AdminOverviewTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        service = new(db, new Clock());
    }

    [Fact]
    public async Task Base_vide_retourne_des_zeros()
    {
        var result = await service.GetAsync();
        Assert.Equal((0L, 0L, 0L), (result.Registrations, result.GeneratedReports, result.SoldCredits));
    }

    [Fact]
    public async Task Compte_les_rapports_et_achats_y_compris_anonymises_sans_dons_ni_depenses()
    {
        db.Users.Add(new AppUser { Id = "demo", DateOfBirth = new(2000, 1, 1),
            Goal = "Test", Timezone = "America/Toronto", TargetSleepHours = 8 });
        db.Reports.Add(new Report { UserId = "demo", DateRangeStart = new(2026, 11, 1),
            DateRangeEnd = new(2026, 11, 7), ScoresJson = "{}", RecommendationsJson = "{}", PdfPath = "termine.pdf" });
        db.Reports.Add(new Report { UserId = "demo", DateRangeStart = new(2026, 11, 1), DateRangeEnd = new(2026, 11, 7) });
        db.CreditTransactions.AddRange(
            new CreditTransaction { UserId = "demo", Type = CreditTransactionType.Purchase, Amount = 30, Balance = 30, ReferenceId = "achat" },
            new CreditTransaction { UserId = null, Type = CreditTransactionType.Purchase, Amount = 30, Balance = 30, ReferenceId = "anonyme" },
            new CreditTransaction { UserId = "demo", Type = CreditTransactionType.FreeGrant, Amount = 10, Balance = 40, ReferenceId = "don" },
            new CreditTransaction { UserId = "demo", Type = CreditTransactionType.Spend, Amount = -1, Balance = 39, ReferenceId = "rapport" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var result = await service.GetAsync();
        Assert.Equal((1L, 1L, 60L), (result.Registrations, result.GeneratedReports, result.SoldCredits));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Annulation_propagee()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(cancellation.Token));
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("GestionnaireAdministrateur")]
    [InlineData("AdminUtilisateur")]
    [InlineData("AdminMateriel")]
    [InlineData("AdminArticle")]
    public void Cinq_roles_acceptes(string role) =>
        Assert.True(AdminAccess.IsAllowed(new(new ClaimsIdentity([new(ClaimTypes.Role, role)], "test"))));

    [Fact]
    public void Utilisateur_ordinaire_et_anonyme_refuses()
    {
        Assert.False(AdminAccess.IsAllowed(new(new ClaimsIdentity([new(ClaimTypes.Role, "User")], "test"))));
        Assert.False(AdminAccess.IsAllowed(new(new ClaimsIdentity([new(ClaimTypes.Role, "SuperAdmin")]))));
    }

    [Fact]
    public async Task Apercu_par_role_expose_seulement_les_files_et_audits_autorises()
    {
        foreach (var role in new[] { "SuperAdmin", "GestionnaireAdministrateur", "AdminUtilisateur", "AdminArticle", "AdminMateriel", "User" })
        {
            db.Roles.Add(new Microsoft.AspNetCore.Identity.IdentityRole { Id = role, Name = role, NormalizedName = role.ToUpperInvariant() });
            db.Users.Add(new AppUser
            {
                Id = role,
                UserName = role + "@ov.test",
                Email = role + "@ov.test",
                NormalizedEmail = (role + "@ov.test").ToUpperInvariant(),
                Status = role == "User" ? AccountStatus.Suspended : AccountStatus.Active,
                Timezone = "UTC",
                Goal = "Test",
                TargetSleepHours = 8,
                DateOfBirth = new(2000, 1, 1)
            });
            db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<string> { UserId = role, RoleId = role });
        }
        db.Articles.AddRange(
            new Article { AuthorUserId = "SuperAdmin", TypeId = 1, Title = "Attente", Slug = "attente", Summary = "s", Body = "b", Status = ArticleStatus.Submitted, RequiresReview = true },
            new Article { AuthorUserId = "SuperAdmin", TypeId = 1, Title = "Publie", Slug = "publie", Summary = "s", Body = "b", Status = ArticleStatus.Published, PublishedAt = new Clock().GetUtcNow().UtcDateTime },
            new Article { AuthorUserId = "SuperAdmin", TypeId = 1, Title = "Planifie", Slug = "planifie", Summary = "s", Body = "b", Status = ArticleStatus.Published, PublishedAt = new Clock().GetUtcNow().UtcDateTime.AddSeconds(1) },
            new Article { AuthorUserId = "SuperAdmin", TypeId = 1, Title = "Sans date", Slug = "sans-date", Summary = "s", Body = "b", Status = ArticleStatus.Published });
        db.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "m", Status = WriterApplicationStatus.Pending, SubmittedAt = DateTime.UtcNow });
        db.Equipment.Add(new sleeptracker.Models.Equipment { CategoryId = 1, Name = "Masque nuit", Description = "d", AffiliateUrl = "https://example.com", DisplayOrder = 1 });
        db.AuditLogs.AddRange(
            new AuditLog { PerformedByUserId = "AdminUtilisateur", AffectedUserId = "User", Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, CreatedAt = DateTime.UtcNow.AddMinutes(-2) },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "AdminArticle", Action = AuditAction.AssignAdminRole, Category = AuditCategory.AdminManagement, CreatedAt = DateTime.UtcNow.AddMinutes(-1) });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var super = await service.GetAsync("SuperAdmin");
        Assert.NotNull(super.Queues);
        Assert.Equal(1L, super.Queues.SuspendedAccounts);
        Assert.Equal(1L, super.Queues.PendingArticles);
        Assert.Equal(1L, super.Queues.PublishedArticles);
        Assert.Equal(1L, super.Queues.PendingWriterApplications);
        Assert.Equal(1L, super.Queues.EquipmentCount);
        Assert.True(super.CanViewAudit);
        Assert.Equal(2, super.RecentAudit!.Count);
        Assert.Empty(db.ChangeTracker.Entries());

        var userAdmin = await service.GetAsync("AdminUtilisateur");
        Assert.NotNull(userAdmin.Queues);
        Assert.Equal(1L, userAdmin.Queues.SuspendedAccounts);
        Assert.Equal(1L, userAdmin.Queues.PendingWriterApplications);
        Assert.Null(userAdmin.Queues.PendingArticles);
        Assert.Null(userAdmin.Queues.PublishedArticles);
        Assert.Null(userAdmin.Queues.EquipmentCount);
        Assert.True(userAdmin.CanViewAudit);
        var onlyUserAudit = Assert.Single(userAdmin.RecentAudit!);
        Assert.Equal(AuditCategory.UserManagement, onlyUserAudit.Category);

        var manager = await service.GetAsync("GestionnaireAdministrateur");
        Assert.Equal(1L, manager.Queues!.SuspendedAccounts);
        Assert.Null(manager.Queues.PendingWriterApplications);
        Assert.Null(manager.Queues.PendingArticles);
        Assert.Null(manager.Queues.EquipmentCount);
        Assert.True(manager.CanViewAudit);
        Assert.Equal(2, manager.RecentAudit!.Count);

        var articleAdmin = await service.GetAsync("AdminArticle");
        Assert.Null(articleAdmin.Queues!.SuspendedAccounts);
        Assert.Equal(1L, articleAdmin.Queues.PendingArticles);
        Assert.Equal(1L, articleAdmin.Queues.PublishedArticles);
        Assert.Null(articleAdmin.Queues.PendingWriterApplications);
        Assert.Null(articleAdmin.Queues.EquipmentCount);
        Assert.False(articleAdmin.CanViewAudit);
        Assert.Empty(articleAdmin.RecentAudit ?? []);

        var equipmentAdmin = await service.GetAsync("AdminMateriel");
        Assert.Null(equipmentAdmin.Queues!.SuspendedAccounts);
        Assert.Null(equipmentAdmin.Queues.PendingArticles);
        Assert.Equal(1L, equipmentAdmin.Queues.EquipmentCount);
        Assert.False(equipmentAdmin.CanViewAudit);
        Assert.Empty(equipmentAdmin.RecentAudit ?? []);
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
