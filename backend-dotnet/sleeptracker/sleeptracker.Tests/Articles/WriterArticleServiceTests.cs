using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Articles;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;
namespace sleeptracker.Tests.Articles;

public sealed class WriterArticleServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminArticleService service;
    private readonly ArticleService publications;
    private static SaveArticleCommand Draft => new(null,"Conseils", "conseils",1,"Résumé","Texte valide",null,[]);
    public WriterArticleServiceTests()
    {
        connection.Open();
        db=new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach(var pair in new[]{("writer","Redacteur"),("other","Redacteur"),("admin","AdminArticle"),("super","SuperAdmin"),("useradmin","AdminUtilisateur"),("user","User")})
        {
            db.Users.Add(new AppUser {Id=pair.Item1,UserName=pair.Item1,DateOfBirth=new(2000,1,1),Timezone="UTC",TargetSleepHours=8,Goal="Test"});
            if(!db.Roles.Local.Any(r=>r.Id==pair.Item2)) db.Roles.Add(new IdentityRole {Id=pair.Item2,Name=pair.Item2,NormalizedName=pair.Item2.ToUpperInvariant()});
            db.UserRoles.Add(new IdentityUserRole<string>{UserId=pair.Item1,RoleId=pair.Item2});
        }
        db.SaveChanges();service=new(db,TimeProvider.System);publications=new(db,TimeProvider.System);
    }
    private async Task<sleeptracker.DTOs.Common.SaveResult<ArticleSaveStatus>> Review(string actor,int id,bool accepted,string? reason) =>
        await service.ReviewAsync(actor,id,accepted,reason,(await service.GetAsync(id))!.SubmissionToken);

    private async Task<int> Create()
    {
        Assert.Equal(ArticleSaveStatus.Saved,(await service.SaveWriterAsync("writer",Draft)).Status);
        return (await service.GetMineAsync("writer")).Single().Id;
    }
    [Fact]
    public async Task Redacteur_enregistre_une_couverture_locale_et_ne_peut_pas_sortir_de_img()
    {
        const string cover="/img/demo/articles/routine-du-soir.webp";
        Assert.Equal(ArticleSaveStatus.Saved,(await service.SaveWriterAsync("writer",Draft with {CoverImageUrl=cover})).Status);
        var id=(await service.GetMineAsync("writer")).Single().Id;
        Assert.Equal(ArticleSaveStatus.InvalidInput,(await service.SaveWriterAsync("writer",Draft with {Id=id,CoverImageUrl="/img/../x"})).Status);
        Assert.Equal(cover,(await service.GetOwnAsync("writer",id))!.CoverImageUrl);
    }
    [Fact]
    public async Task Brouillon_soumission_acceptation_et_verrouillage()
    {
        var id=await Create();
        Assert.Empty((await publications.GetListAsync(null,null)).Articles);
        Assert.False(await service.SetPublishedAsync(id,true));
        Assert.Equal(ArticleSaveStatus.Saved,await service.SubmitAsync("writer",id));
        Assert.Equal(ArticleSaveStatus.Forbidden,(await service.SaveWriterAsync("writer",Draft with {Id=id,Body="Interdit"})).Status);
        Assert.Equal(ArticleSaveStatus.Forbidden,(await service.SaveAsync("admin",Draft with {Id=id})).Status);
        Assert.Equal(ArticleSaveStatus.Saved,(await Review("admin",id,true,null)).Status);
        Assert.NotNull(await publications.GetBySlugAsync("conseils"));
        Assert.Equal(ArticleSaveStatus.Conflict,(await Review("admin",id,false,"Trop tard")).Status);
        Assert.Equal(ArticleSaveStatus.Conflict,await service.SubmitAsync("writer",id));
        Assert.Equal(ArticleSaveStatus.Forbidden,(await service.SaveWriterAsync("writer",Draft with {Id=id})).Status);
        Assert.Equal(ArticleStatus.Published,(await service.GetOwnAsync("writer",id))!.Status);
    }
    [Fact]
    public async Task Refus_motive_correction_et_resoumission()
    {
        var id=await Create();await service.SubmitAsync("writer",id);
        Assert.Equal(ArticleSaveStatus.InvalidInput,(await Review("admin",id,false,"  ")).Status);
        Assert.Equal(ArticleSaveStatus.InvalidInput,(await Review("admin",id,false,new string('x',2001))).Status);
        Assert.Equal(ArticleSaveStatus.Saved,(await Review("super",id,false,"  Préciser les sources  ")).Status);
        Assert.Equal("Préciser les sources",(await service.GetOwnAsync("writer",id))!.RejectionReason);
        Assert.Null(await publications.GetBySlugAsync("conseils"));
        Assert.Equal(ArticleSaveStatus.Saved,(await service.SaveWriterAsync("writer",Draft with {Id=id,Body="Sources précisées"})).Status);
        Assert.Equal(ArticleSaveStatus.Saved,await service.SubmitAsync("writer",id));
        Assert.Null((await service.GetOwnAsync("writer",id))!.RejectionReason);
        Assert.Equal(ArticleSaveStatus.Saved,(await Review("admin",id,true,null)).Status);
    }
    [Fact]
    public async Task Autre_auteur_et_roles_non_autorises_refuses()
    {
        var id=await Create();
        Assert.Null(await service.GetOwnAsync("other",id));Assert.Empty(await service.GetMineAsync("other"));
        Assert.Equal(ArticleSaveStatus.Forbidden,(await service.SaveWriterAsync("other",Draft with {Id=id})).Status);
        Assert.Equal(ArticleSaveStatus.Conflict,await service.SubmitAsync("other",id));
        Assert.Equal(ArticleSaveStatus.Forbidden,(await service.SaveWriterAsync("user",Draft)).Status);
        Assert.Equal(ArticleSaveStatus.Forbidden,await service.SubmitAsync("user",id));
        await service.SubmitAsync("writer",id);
        foreach(var actor in new[]{"writer","other","user","useradmin"})
            Assert.Equal(ArticleSaveStatus.Forbidden,(await Review(actor,id,true,null)).Status);
        db.UserRoles.Add(new IdentityUserRole<string>{UserId="writer",RoleId="AdminArticle"});await db.SaveChangesAsync();
        Assert.Equal(ArticleSaveStatus.Conflict,(await Review("writer",id,true,null)).Status);
    }
    [Fact]
    public async Task Role_retire_et_compte_suspendu_verifies_en_base()
    {
        var id=await Create();
        var role=await db.UserRoles.SingleAsync(r=>r.UserId=="writer");db.UserRoles.Remove(role);await db.SaveChangesAsync();
        Assert.Equal(ArticleSaveStatus.Forbidden,await service.SubmitAsync("writer",id));
        db.UserRoles.Add(new IdentityUserRole<string>{UserId="writer",RoleId="Redacteur"});await db.SaveChangesAsync();
        await service.SubmitAsync("writer",id);
        var admin=await db.Users.SingleAsync(u=>u.Id=="admin");admin.Status=AccountStatus.Suspended;await db.SaveChangesAsync();
        Assert.Equal(ArticleSaveStatus.Forbidden,(await Review("admin",id,true,null)).Status);
    }
    [Fact]
    public async Task Date_forgee_ne_rend_pas_public_un_brouillon()
    {
        var id=await Create();db.ChangeTracker.Clear();var a=await db.Articles.SingleAsync(a=>a.Id==id);
        a.PublishedAt=DateTime.UtcNow.AddDays(-1);await db.SaveChangesAsync();
        Assert.Null(await publications.GetBySlugAsync(a.Slug));
        Assert.Empty((await publications.GetListAsync(null,null)).Articles);
    }
    [Fact]
    public async Task Depublication_impose_une_nouvelle_soumission()
    {
        var id=await Create();await service.SubmitAsync("writer",id);await Review("admin",id,true,null);
        db.ChangeTracker.Clear();Assert.True(await service.SetPublishedAsync(id,false));
        Assert.Null(await publications.GetBySlugAsync("conseils"));Assert.False(await service.SetPublishedAsync(id,true));
        Assert.Equal(ArticleSaveStatus.Saved,(await service.SaveWriterAsync("writer",Draft with {Id=id})).Status);
        Assert.Equal(ArticleSaveStatus.Saved,await service.SubmitAsync("writer",id));
    }
    [Fact]
    public async Task Validation_existante_sans_ecriture_partielle()
    {
        Assert.Equal(ArticleSaveStatus.InvalidInput,(await service.SaveWriterAsync("writer",Draft with {Body="<script>x</script>"})).Status);
        Assert.Empty(await service.GetMineAsync("writer"));
        await Create();Assert.Equal(ArticleSaveStatus.DuplicateSlug,(await service.SaveWriterAsync("other",Draft)).Status);
    }
    [Fact]
    public async Task Ancien_formulaire_ne_peut_pas_publier_une_nouvelle_soumission()
    {
        var id=await Create();await service.SubmitAsync("writer",id);
        var oldToken=(await service.GetAsync(id))!.SubmissionToken;
        Assert.Equal(ArticleSaveStatus.Saved,(await service.ReviewAsync("admin",id,false,"Corriger",oldToken)).Status);
        await service.SaveWriterAsync("writer",Draft with {Id=id,Body="Nouveau contenu"});await service.SubmitAsync("writer",id);
        Assert.NotEqual(oldToken,(await service.GetAsync(id))!.SubmissionToken);
        Assert.Equal(ArticleSaveStatus.Conflict,(await service.ReviewAsync("super",id,true,null,oldToken)).Status);
        Assert.Null(await publications.GetBySlugAsync("conseils"));
        Assert.Equal(ArticleStatus.Submitted,(await service.GetAsync(id))!.Status);
        Assert.Equal(ArticleSaveStatus.Saved,(await Review("super",id,true,null)).Status);
    }
    public void Dispose(){db.Dispose();connection.Dispose();}
}
