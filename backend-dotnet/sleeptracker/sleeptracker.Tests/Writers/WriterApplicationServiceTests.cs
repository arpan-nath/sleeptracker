using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Writers;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Writers;
using sleeptracker.Tests.Scoring;
using UglyToad.PdfPig.Writer;
namespace sleeptracker.Tests.Writers;

public sealed class WriterApplicationServiceTests : IDisposable
{
    private readonly SqliteConnection connection=new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly WriterApplicationService service;
    internal static byte[] Pdf(){var builder=new PdfDocumentBuilder();builder.AddPage(595,842);return builder.Build();}
    public WriterApplicationServiceTests()
    {
        connection.Open();db=new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);db.Database.EnsureCreated();
        foreach(var name in new[]{"User","SuperAdmin","AdminUtilisateur","AdminArticle","AdminMateriel","GestionnaireAdministrateur","Redacteur"})
        {
            db.Roles.Add(new IdentityRole{Id=name,Name=name,NormalizedName=name.ToUpperInvariant()});
            db.Users.Add(new AppUser{Id=name,UserName=name,Email=name+"@test",TargetSleepHours=8,DateOfBirth=new(2000,1,1),Timezone="UTC",Goal="Test",SecurityStamp="initial"});
            db.UserRoles.Add(new IdentityUserRole<string>{UserId=name,RoleId=name});
        }
        db.SaveChanges();service=new(db,Options.Create(new WriterApplicationOptions{MaxCvSizeMb=1}),TimeProvider.System);
    }
    public void Dispose(){db.Dispose();connection.Dispose();}
    private Task<sleeptracker.DTOs.Common.SaveResult<WriterApplicationResult>> Submit(string user="User",byte[]? data=null,string name="cv.pdf") => service.SubmitAsync(user,"Motivation de test",name,new MemoryStream(data??Pdf()));
    [Fact]
    public async Task Filtres_courriel_et_statut_appliques_avant_pagination()
    {
        for (var i = 0; i < 21; i++)
            db.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "Test", Status = WriterApplicationStatus.Rejected, SubmittedAt = DateTime.UtcNow.AddMinutes(-i) });
        db.WriterApplications.Add(new WriterApplication { UserId = "AdminArticle", Motivation = "Test", Status = WriterApplicationStatus.Accepted, SubmittedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var result = await service.GetListAsync(2, search: " USER@Test ", status: WriterApplicationStatus.Rejected);
        Assert.Single(result.Applications);
        Assert.Equal(2, result.PageCount);
        Assert.Equal("USER@Test", result.Search);
        Assert.Equal(WriterApplicationStatus.Rejected, result.Status);
        Assert.Empty((await service.GetListAsync(1, search: "user@test", status: WriterApplicationStatus.Accepted)).Applications);
        Assert.Single((await service.GetListAsync(1, status: WriterApplicationStatus.Accepted)).Applications);
    }

    [Fact]
    public async Task Role_redacteur_ne_peut_pas_etre_attribue_manuellement_mais_peut_etre_retire()
    {
        var admin=new sleeptracker.Services.AdminUserService(db,TimeProvider.System);
        Assert.Equal(sleeptracker.DTOs.Admin.AdminUserChangeStatus.Forbidden,await admin.ChangeRoleAsync("SuperAdmin","User","Redacteur",true));
        await Submit();var app=(await service.GetMineAsync("User"))!;
        await service.DecideAsync("AdminUtilisateur",app.Id,true,null);
        Assert.Equal(sleeptracker.DTOs.Admin.AdminUserChangeStatus.Changed,await admin.ChangeRoleAsync("SuperAdmin","User","Redacteur",false));
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task Decision_supprime_cv_et_attribue_role_seulement_si_acceptee(bool accepted)
    {
        Assert.Equal(WriterApplicationResult.Saved,(await Submit()).Status);
        var app=(await service.GetMineAsync("User"))!;Assert.Equal(WriterApplicationStatus.Pending,app.Status);
        Assert.NotNull(await service.GetCvAsync("AdminUtilisateur",app.Id));
        var result=await service.DecideAsync("AdminUtilisateur",app.Id,accepted,"Expérience insuffisante");
        Assert.Equal(WriterApplicationResult.Saved,result.Status);
        Assert.Null(await service.GetCvAsync("SuperAdmin",app.Id));
        Assert.Null((await db.WriterApplications.SingleAsync()).CvContent);
        Assert.Equal(accepted,await service.IsWriterAsync("User"));
        Assert.Equal(1,await db.AuditLogs.CountAsync());
        Assert.Equal(WriterApplicationResult.AlreadyDecided,(await service.DecideAsync("SuperAdmin",app.Id,!accepted,"Autre motif")).Status);
        // #65 : plus de « une candidature par compte » ; juste après la décision, déjà rédacteur ou délai après refus
        Assert.Equal(accepted?WriterApplicationResult.AlreadyWriter:WriterApplicationResult.ReapplyTooSoon,(await Submit()).Status);
        Assert.Equal(1,await db.AuditLogs.CountAsync());
    }
    [Theory]
    [InlineData("User")] [InlineData("AdminArticle")] [InlineData("AdminMateriel")] [InlineData("GestionnaireAdministrateur")]
    public async Task Cv_et_decisions_interdits_aux_autres_roles(string role)
    {
        await Submit();var app=(await service.GetMineAsync("User"))!;
        Assert.Null(await service.GetCvAsync(role,app.Id));
        Assert.Equal(WriterApplicationResult.Forbidden,(await service.DecideAsync(role,app.Id,true,null)).Status);
        Assert.NotNull((await db.WriterApplications.SingleAsync()).CvContent);
    }
    [Fact]
    public async Task Auto_validation_et_compte_suspendu_refuses()
    {
        await Submit("SuperAdmin");var app=(await service.GetMineAsync("SuperAdmin"))!;
        Assert.Equal(WriterApplicationResult.Forbidden,(await service.DecideAsync("SuperAdmin",app.Id,true,null)).Status);
        await Submit();var mine=(await service.GetMineAsync("User"))!;
        (await db.Users.SingleAsync(u=>u.Id=="User")).Status=AccountStatus.Suspended;await db.SaveChangesAsync();
        Assert.Equal(WriterApplicationResult.InvalidInput,(await service.DecideAsync("SuperAdmin",mine.Id,true,null)).Status);
        Assert.NotNull(await service.GetCvAsync("SuperAdmin",mine.Id));
    }
    [Fact]
    public async Task Taille_reelle_et_signature_PDF_invalide_refusees()
    {
        Assert.Equal(WriterApplicationResult.InvalidInput,(await Submit(data:new byte[1024*1024+1])).Status);
        Assert.Equal(WriterApplicationResult.InvalidInput,(await Submit(data:System.Text.Encoding.UTF8.GetBytes("%PDF-1.7 faux fichier"))).Status);
        Assert.Equal(WriterApplicationResult.InvalidInput,(await Submit(name:"cv.txt")).Status);
        Assert.Empty(await db.WriterApplications.ToListAsync());
    }
    [Fact]
    public async Task Motivation_et_motif_refus_obligatoires_et_conservation_cv_sur_erreur()
    {
        Assert.Equal(WriterApplicationResult.InvalidInput,(await service.SubmitAsync("User"," ","cv.pdf",new MemoryStream(Pdf()))).Status);
        await Submit();var app=(await service.GetMineAsync("User"))!;
        Assert.Equal(WriterApplicationResult.InvalidInput,(await service.DecideAsync("SuperAdmin",app.Id,false," ")).Status);
        Assert.NotNull(await service.GetCvAsync("SuperAdmin",app.Id));
        Assert.Equal(WriterApplicationResult.AlreadyWriter,(await Submit("Redacteur")).Status);
    }
    [Fact]
    public async Task Suppression_du_candidat_efface_aussi_le_cv()
    {
        await Submit();db.Users.Remove(await db.Users.SingleAsync(u=>u.Id=="User"));await db.SaveChangesAsync();
        Assert.Empty(await db.WriterApplications.ToListAsync());
    }
}
