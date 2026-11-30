using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;
namespace sleeptracker.Tests.Admin;

public sealed class AdminUserServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminUserService service;
    public AdminUserServiceTests()
    {
        connection.Open();db=new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach(var role in new[]{"SuperAdmin","GestionnaireAdministrateur","AdminUtilisateur","AdminArticle","AdminMateriel","User"})
        {
            db.Roles.Add(new IdentityRole {Id=role,Name=role,NormalizedName=role.ToUpperInvariant()});
            db.Users.Add(new AppUser {Id=role,UserName=role,Email=role+"@test",NormalizedEmail=(role+"@test").ToUpperInvariant(),Status=AccountStatus.Active,Timezone="UTC",Goal="Test",TargetSleepHours=8,DateOfBirth=new(2000,1,1),SecurityStamp="initial",ConcurrencyStamp="initial"});
            db.UserRoles.Add(new IdentityUserRole<string> {UserId=role,RoleId=role});
        }
        db.SaveChanges();service=new(db,TimeProvider.System);
    }
    public void Dispose(){db.Dispose();connection.Dispose();}
    [Fact]
    public async Task Suspension_reactivation_et_audit_atomique()
    {
        Assert.Equal(AdminUserChangeStatus.Changed,await service.ChangeStatusAsync("AdminUtilisateur","User",true));
        var user=await db.Users.SingleAsync(u=>u.Id=="User");Assert.Equal(AccountStatus.Suspended,user.Status);Assert.NotEqual("initial",user.SecurityStamp);
        var audit=Assert.Single(await db.AuditLogs.ToListAsync());Assert.Equal("AdminUtilisateur",audit.PerformedByUserId);Assert.Equal("User",audit.AffectedUserId);Assert.Equal(AuditAction.ChangeUserStatus,audit.Action);
        Assert.Equal(AdminUserChangeStatus.Unchanged,await service.ChangeStatusAsync("AdminUtilisateur","User",true));Assert.Equal(1,await db.AuditLogs.CountAsync());
        Assert.Equal(AdminUserChangeStatus.Changed,await service.ChangeStatusAsync("AdminUtilisateur","User",false));Assert.Equal(2,await db.AuditLogs.CountAsync());
    }
    [Theory]
    [InlineData("AdminUtilisateur","AdminArticle","AdminMateriel")]
    [InlineData("AdminUtilisateur","User","SuperAdmin")]
    [InlineData("GestionnaireAdministrateur","User","SuperAdmin")]
    [InlineData("GestionnaireAdministrateur","SuperAdmin","AdminArticle")]
    [InlineData("AdminArticle","User","User")]
    [InlineData("SuperAdmin","SuperAdmin","SuperAdmin")]
    public async Task Elevation_et_modifications_interdites_sans_audit(string actor,string target,string role)
    {
        Assert.Equal(AdminUserChangeStatus.Forbidden,await service.ChangeRoleAsync(actor,target,role,false));
        Assert.Equal(AdminUserChangeStatus.Forbidden,await service.ChangeRoleAsync(actor,target,role,true));
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Fact]
    public async Task Gestionnaire_attribue_role_specialise_mais_pas_a_lui_meme()
    {
        Assert.Equal(AdminUserChangeStatus.Changed,await service.ChangeRoleAsync("GestionnaireAdministrateur","User","AdminArticle",true));
        Assert.Contains("AdminArticle",(await service.GetAsync("SuperAdmin","User"))!.User.Roles);
        Assert.Equal(AdminUserChangeStatus.Forbidden,await service.ChangeRoleAsync("GestionnaireAdministrateur","GestionnaireAdministrateur","AdminArticle",true));
        Assert.Equal(AdminUserChangeStatus.Changed,await service.ChangeRoleAsync("GestionnaireAdministrateur","User","AdminArticle",false));
        Assert.Equal(2,await db.AuditLogs.CountAsync());
    }
    [Theory]
    [InlineData("SuperAdmin","SuperAdmin")]
    [InlineData("AdminUtilisateur","AdminUtilisateur")]
    [InlineData("AdminUtilisateur","AdminMateriel")]
    [InlineData("GestionnaireAdministrateur","SuperAdmin")]
    public async Task Suspension_protegee(string actor,string target) => Assert.Equal(AdminUserChangeStatus.Forbidden,await service.ChangeStatusAsync(actor,target,true));
    [Fact]
    public async Task Acteur_suspendu_et_cible_desactivee_refuses()
    {
        (await db.Users.SingleAsync(u=>u.Id=="AdminUtilisateur")).Status=AccountStatus.Suspended;
        (await db.Users.SingleAsync(u=>u.Id=="User")).Status=AccountStatus.Deactivated;await db.SaveChangesAsync();
        Assert.Equal(AdminUserChangeStatus.Forbidden,await service.ChangeStatusAsync("AdminUtilisateur","User",false));
        Assert.Equal(AdminUserChangeStatus.InvalidInput,await service.ChangeStatusAsync("SuperAdmin","User",false));
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Fact]
    public async Task Recherche_paginee_stable_et_bornes()
    {
        for(var i=0;i<25;i++) db.Users.Add(new AppUser {Id="page"+i,Email=$"page{i:00}@test",NormalizedEmail=$"PAGE{i:00}@TEST",Timezone="UTC",Goal="Test",TargetSleepHours=8,DateOfBirth=new(2000,1,1)});
        await db.SaveChangesAsync();
        var first=await service.SearchAsync(" page ",0);Assert.Equal(25,first.Total);Assert.Equal(20,first.Users.Count);Assert.Equal(1,first.Page);
        var last=await service.SearchAsync("PAGE",999);Assert.Equal(5,last.Users.Count);Assert.Equal(2,last.Page);
        Assert.Empty(first.Users.Select(u=>u.Id).Intersect(last.Users.Select(u=>u.Id)));
        Assert.Empty((await service.SearchAsync("absent",1)).Users);
        Assert.Null(await service.GetAsync("SuperAdmin","absent"));
        Assert.Equal(AdminUserChangeStatus.NotFound,await service.ChangeStatusAsync("SuperAdmin","absent",true));
    }

    [Fact]
    public async Task Fiche_utilisateur_retourne_credits_rapports_et_audit_filtre_par_role()
    {
        var baseTime = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
        for (var i = 1; i <= 12; i++)
        {
            db.CreditTransactions.Add(new CreditTransaction
            {
                UserId = "User",
                Type = i == 1 ? CreditTransactionType.FreeGrant : CreditTransactionType.Purchase,
                Amount = 10,
                Balance = i * 10,
                ReferenceId = "ref-" + i,
                CreatedAt = baseTime.AddHours(i)
            });
            db.Reports.Add(new Report
            {
                UserId = "User",
                DateRangeStart = new DateOnly(2026, 10, i),
                DateRangeEnd = new DateOnly(2026, 10, i + 6),
                ScoresJson = "{}",
                RecommendationsJson = "{}",
                CreatedAt = baseTime.AddHours(i)
            });
        }
        db.AuditLogs.AddRange(
            new AuditLog { PerformedByUserId = "AdminUtilisateur", AffectedUserId = "User", Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}", CreatedAt = baseTime.AddDays(1) },
            new AuditLog { PerformedByUserId = "SuperAdmin", AffectedUserId = "User", Action = AuditAction.AssignAdminRole, Category = AuditCategory.AdminManagement, Details = "{\"Role\":\"AdminArticle\",\"Assigned\":true}", CreatedAt = baseTime.AddDays(2) });
        await db.SaveChangesAsync();

        var superDetail = await service.GetAsync("SuperAdmin", "User");
        Assert.NotNull(superDetail);
        Assert.Equal(120, superDetail.CreditBalance);
        Assert.Equal(10, superDetail.RecentCreditTransactions!.Count);
        Assert.Equal(120, superDetail.RecentCreditTransactions[0].Balance);
        Assert.Equal(12, superDetail.ReportCount);
        Assert.Equal(10, superDetail.RecentReports!.Count);
        Assert.Equal(2, superDetail.RecentAuditLogs!.Count);

        var userAdminDetail = await service.GetAsync("AdminUtilisateur", "User");
        Assert.NotNull(userAdminDetail);
        Assert.Equal(120, userAdminDetail.CreditBalance);
        Assert.Equal(12, userAdminDetail.ReportCount);
        var onlyUserAudit = Assert.Single(userAdminDetail.RecentAuditLogs!);
        Assert.Equal(AuditCategory.UserManagement, onlyUserAudit.Category);
    }
}
