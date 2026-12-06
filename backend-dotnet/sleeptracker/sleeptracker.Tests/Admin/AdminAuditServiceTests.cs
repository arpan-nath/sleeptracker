using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Admin;

public sealed class AdminAuditServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminAuditService service;

    public AdminAuditServiceTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var role in new[] { "SuperAdmin", "GestionnaireAdministrateur", "AdminUtilisateur", "AdminArticle", "AdminMateriel", "User", "Redacteur" })
        {
            db.Roles.Add(new IdentityRole { Id = role, Name = role, NormalizedName = role.ToUpperInvariant() });
            db.Users.Add(new AppUser
            {
                Id = role,
                UserName = role + "@audit.test",
                Email = role + "@audit.test",
                NormalizedEmail = (role + "@audit.test").ToUpperInvariant(),
                Status = AccountStatus.Active,
                Timezone = "UTC",
                Goal = "Test",
                TargetSleepHours = 8,
                DateOfBirth = new(2000, 1, 1)
            });
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = role, RoleId = role });
        }
        db.SaveChanges();
        service = new(db);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    [Fact]
    public async Task Importance_filtre_avant_pagination_et_conserve_la_portee_des_roles()
    {
        for (var i = 0; i < 25; i++)
            db.AuditLogs.Add(new AuditLog { PerformedByUserId = "User", Action = AuditAction.DeleteAccount,
                Category = AuditCategory.UserManagement, CreatedAt = DateTime.UtcNow.AddMinutes(-i) });
        db.AuditLogs.AddRange(
            new AuditLog { PerformedByUserId = "SuperAdmin", Action = AuditAction.DeleteArticle, Category = AuditCategory.Article, CreatedAt = DateTime.UtcNow },
            new AuditLog { PerformedByUserId = "User", Action = AuditAction.Login, Category = AuditCategory.Authentication, CreatedAt = DateTime.UtcNow },
            new AuditLog { PerformedByUserId = "SuperAdmin", Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var result = await service.SearchAsync("SuperAdmin", new(Importance: "deletion", Page: 2));
        Assert.Equal(26, result.Total);
        Assert.Equal(2, result.PageCount);
        Assert.Equal(6, result.Entries.Count);
        Assert.Equal("deletion", result.Importance);
        Assert.All(result.Entries, e => Assert.Equal("deletion", AdminAuditFormatter.Importance(e.Action)));
        Assert.Equal(25, (await service.SearchAsync("AdminUtilisateur", new(Importance: "deletion"))).Total);
        Assert.Empty((await service.SearchAsync("SuperAdmin", new(Importance: "deletion", Action: AuditAction.Login))).Entries);
        Assert.Single((await service.SearchAsync("SuperAdmin", new(Importance: "sensitive", RoleFilter: "SuperAdmin"))).Entries);
    }

    [Fact]
    public async Task Filtre_dates_inclusives_avant_pagination()
    {
        var day = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        foreach (var at in new[] { day.AddTicks(-1), day, day.AddHours(23), day.AddDays(1) })
            db.AuditLogs.Add(new AuditLog { PerformedByUserId = "User", Action = AuditAction.Login, Category = AuditCategory.Authentication, CreatedAt = at });
        await db.SaveChangesAsync();
        var result = await service.SearchAsync("SuperAdmin", new AdminAuditQuery(From: new(2026, 11, 30), To: new(2026, 11, 30)));
        Assert.Equal(2, result.Total);
        Assert.All(result.Entries, entry => Assert.Equal(day.Date, entry.CreatedAt.Date));
        Assert.Equal(new DateOnly(2026, 11, 30), result.From);
        Assert.Empty((await service.SearchAsync("AdminUtilisateur", new AdminAuditQuery(From: new(2026, 11, 30), To: new(2026, 11, 30)))).Entries);
    }

    [Fact]
    public async Task Filtre_redacteur_couvre_acteur_et_cible_sans_elargir_les_permissions()
    {
        db.AuditLogs.AddRange(
            new AuditLog { PerformedByUserId = "Redacteur", Action = AuditAction.Login, Category = AuditCategory.Authentication, CreatedAt = DateTime.UtcNow },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "Redacteur", Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, CreatedAt = DateTime.UtcNow },
            new AuditLog { PerformedByUserId = "User", Action = AuditAction.Login, Category = AuditCategory.Authentication, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var result = await service.SearchAsync("SuperAdmin", new(RoleFilter: "Redacteur"));
        Assert.Equal(2, result.Total);
        Assert.Equal("Redacteur", result.RoleFilter);
        Assert.Single((await service.SearchAsync("AdminUtilisateur", new(RoleFilter: "Redacteur"))).Entries);
        Assert.Single((await service.SearchAsync("SuperAdmin", new(RoleFilter: "Redacteur", Action: AuditAction.Login))).Entries);
        Assert.Empty((await service.SearchAsync("SuperAdmin", new(RoleFilter: "inconnu"))).Entries);
    }

    [Theory]
    [InlineData("SuperAdmin", true, true)]
    [InlineData("GestionnaireAdministrateur", true, true)]
    [InlineData("AdminUtilisateur", true, false)]
    [InlineData("AdminArticle", false, false)]
    [InlineData("AdminMateriel", false, false)]
    [InlineData("User", false, false)]
    [InlineData("Redacteur", false, false)]
    public void Politique_audit_et_portee_des_categories_selon_le_role(string role, bool allowed, bool allCategories)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.Role, role)], "test"));
        Assert.Equal(allowed, AdminAuditAccess.IsAllowed(principal));
        Assert.Equal(allCategories, AdminAuditAccess.CanViewAllCategories(principal));
    }

    [Fact]
    public void Anonyme_refuse_par_AdminAuditAccess()
    {
        var unauthenticated = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.Role, "SuperAdmin")]));
        Assert.False(AdminAuditAccess.IsAllowed(unauthenticated));
        Assert.False(AdminAuditAccess.CanViewAllCategories(unauthenticated));
    }

    [Fact]
    public async Task AdminUtilisateur_ne_voit_que_UserManagement_meme_avec_filtre_AdminManagement()
    {
        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        db.AuditLogs.AddRange(
            new AuditLog { PerformedByUserId = "AdminUtilisateur", AffectedUserId = "User", Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}", CreatedAt = now.AddMinutes(-2) },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "AdminArticle", Action = AuditAction.AssignAdminRole, Category = AuditCategory.AdminManagement, Details = "{\"Role\":\"AdminArticle\",\"Assigned\":true}", CreatedAt = now.AddMinutes(-1) },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "User", Action = AuditAction.GenerateReport, Category = AuditCategory.Report, CreatedAt = now });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var allVisible = await service.SearchAsync("AdminUtilisateur", new());
        Assert.False(allVisible.CanViewAllCategories);
        var entry = Assert.Single(allVisible.Entries);
        Assert.Equal(AuditCategory.UserManagement, entry.Category);
        Assert.Equal(AuditAction.ChangeUserStatus, entry.Action);
        Assert.Equal("AdminUtilisateur@audit.test", entry.PerformedByEmail);
        Assert.Equal("User@audit.test", entry.AffectedUserEmail);
        Assert.Empty(db.ChangeTracker.Entries());

        var forced = await service.SearchAsync("AdminUtilisateur", new(Category: AuditCategory.AdminManagement));
        Assert.Empty(forced.Entries);
        Assert.Equal(0, forced.Total);
    }

    [Theory]
    [InlineData("GestionnaireAdministrateur")]
    [InlineData("SuperAdmin")]
    public async Task Gestionnaire_et_SuperAdmin_voient_toutes_les_categories_et_peuvent_filtrer(string actor)
    {
        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        db.AuditLogs.AddRange(
            new AuditLog { PerformedByUserId = "AdminUtilisateur", AffectedUserId = "User", Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, CreatedAt = now.AddMinutes(-2) },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "AdminArticle", Action = AuditAction.AssignAdminRole, Category = AuditCategory.AdminManagement, CreatedAt = now.AddMinutes(-1) });
        await db.SaveChangesAsync();

        var all = await service.SearchAsync(actor, new());
        Assert.True(all.CanViewAllCategories);
        Assert.Equal(2, all.Total);
        Assert.Equal(AuditAction.AssignAdminRole, all.Entries[0].Action);
        Assert.Equal(AuditAction.ChangeUserStatus, all.Entries[1].Action);

        var adminOnly = await service.SearchAsync(actor, new(Category: AuditCategory.AdminManagement));
        Assert.Single(adminOnly.Entries);
        Assert.Equal(AuditCategory.AdminManagement, adminOnly.Entries[0].Category);

        var byAction = await service.SearchAsync(actor, new(Action: AuditAction.ChangeUserStatus));
        Assert.Single(byAction.Entries);
        Assert.Equal(AuditAction.ChangeUserStatus, byAction.Entries[0].Action);
    }

    [Fact]
    public async Task Recherche_par_courriel_acteur_ou_cible_et_pagination_20_par_page()
    {
        var start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 25; i++)
        {
            db.AuditLogs.Add(new AuditLog
            {
                PerformedByUserId = i % 2 == 0 ? "SuperAdmin" : "AdminUtilisateur",
                AffectedUserId = i == 24 ? "Redacteur" : "User",
                Action = AuditAction.ChangeUserStatus,
                Category = AuditCategory.UserManagement,
                CreatedAt = start.AddMinutes(i)
            });
        }
        db.AuditLogs.Add(new AuditLog
        {
            PerformedByUserId = null,
            AffectedUserId = null,
            Action = AuditAction.DeleteAccount,
            Category = AuditCategory.UserManagement,
            CreatedAt = start.AddMinutes(30)
        });
        await db.SaveChangesAsync();

        var page1 = await service.SearchAsync("SuperAdmin", new(Page: 0));
        Assert.Equal(26, page1.Total);
        Assert.Equal(2, page1.PageCount);
        Assert.Equal(1, page1.Page);
        Assert.Equal(20, page1.Entries.Count);
        Assert.Null(page1.Entries[0].PerformedByEmail);
        Assert.Null(page1.Entries[0].AffectedUserEmail);

        var page2 = await service.SearchAsync("SuperAdmin", new(Page: 99));
        Assert.Equal(2, page2.Page);
        Assert.Equal(6, page2.Entries.Count);
        Assert.Empty(page1.Entries.Select(e => e.Id).Intersect(page2.Entries.Select(e => e.Id)));

        var byAffected = await service.SearchAsync("SuperAdmin", new(Search: " redacteur@audit.test "));
        var match = Assert.Single(byAffected.Entries);
        Assert.Equal("Redacteur@audit.test", match.AffectedUserEmail);

        var byActor = await service.SearchAsync("SuperAdmin", new(Search: "ADMINUTILISATEUR"));
        Assert.Equal(12, byActor.Total);
    }

    [Fact]
    public async Task GetForUserAsync_retourne_acteur_ou_cible_selon_permissions_audit()
    {
        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        db.AuditLogs.AddRange(
            new AuditLog { PerformedByUserId = "AdminUtilisateur", AffectedUserId = "User", Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, CreatedAt = now.AddMinutes(-3) },
            new AuditLog { PerformedByUserId = "User", AffectedUserId = "User", Action = AuditAction.ExportUserData, Category = AuditCategory.UserManagement, CreatedAt = now.AddMinutes(-2) },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "User", Action = AuditAction.AssignAdminRole, Category = AuditCategory.AdminManagement, CreatedAt = now.AddMinutes(-1) },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "AdminArticle", Action = AuditAction.ChangeAdminRole, Category = AuditCategory.AdminManagement, CreatedAt = now });
        await db.SaveChangesAsync();

        var forAdminUser = await service.GetForUserAsync("AdminUtilisateur", "User");
        Assert.Equal(2, forAdminUser.Count);
        Assert.All(forAdminUser, e => Assert.Equal(AuditCategory.UserManagement, e.Category));

        var forSuperAdmin = await service.GetForUserAsync("SuperAdmin", "User");
        Assert.Equal(3, forSuperAdmin.Count);
        Assert.Contains(forSuperAdmin, e => e.Category == AuditCategory.AdminManagement);
    }

    [Fact]
    public void Formateur_details_produit_des_resumes_lisibles()
    {
        var localizer = new FakeLocalizer();
        Assert.Equal("Active → Suspended", AdminAuditFormatter.FormatDetails("{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}", localizer));
        Assert.Equal("Assigned: AdminArticle", AdminAuditFormatter.FormatDetails("{\"Role\":\"AdminArticle\",\"Assigned\":true}", localizer));
        Assert.Equal("Removed: AdminArticle", AdminAuditFormatter.FormatDetails("{\"Role\":\"AdminArticle\",\"Assigned\":false}", localizer));
        Assert.Equal("Accepted: Redacteur", AdminAuditFormatter.FormatDetails("Accepted: Redacteur", localizer));
        Assert.Equal("Rejected", AdminAuditFormatter.FormatDetails("Rejected", localizer));
        Assert.Equal("—", AdminAuditFormatter.FormatDetails(null, localizer));
    }

    [Fact]
    public async Task Generation_rapport_admin_est_filtrable_comme_activite_courante()
    {
        AuditTrail.Add(db, "SuperAdmin", AuditAction.GenerateAdminReport, AuditCategory.Report,
            new { From = "2026-11-01", To = "2026-11-14", ComparisonMode = "Custom", ReferenceFrom = "2026-10-01", ReferenceTo = "2026-10-07" });
        await db.SaveChangesAsync();
        var page = await service.SearchAsync("SuperAdmin", new(Action: AuditAction.GenerateAdminReport, Importance: "routine"));
        var trace = Assert.Single(page.Entries);
        var text = AdminAuditFormatter.FormatDetails(trace.Details, new FakeLocalizer());
        Assert.Contains("Analyzed period: 2026-11-01 — 2026-11-14", text);
        Assert.Contains("Reference period: 2026-10-01 — 2026-10-07", text);
        Assert.DoesNotContain("{", text);
        Assert.Empty((await service.SearchAsync("SuperAdmin", new(Action: AuditAction.GenerateAdminReport, Importance: "sensitive"))).Entries);
        Assert.Empty((await service.SearchAsync("AdminUtilisateur", new(Action: AuditAction.GenerateAdminReport))).Entries);
    }

    private sealed class FakeLocalizer : IStringLocalizer
    {
        public LocalizedString this[string name] => new(name, name);
        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(name, arguments));
        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
