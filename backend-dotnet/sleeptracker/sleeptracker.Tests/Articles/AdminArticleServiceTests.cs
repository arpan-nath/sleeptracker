using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Articles;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Articles;

public sealed class AdminArticleServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminArticleService admin;
    private readonly ArticleService publications;
    private readonly Clock clock = new();
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026,11,27,12,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private static SaveArticleCommand Draft => new(null,"L’été et le sommeil",null,1,"Résumé","## Conseils\n- Dormir\n\nUn paragraphe.","https://example.com/photo.jpg",[" Routine ","routine","repos"]);

    public AdminArticleServiceTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var id in new[] { "auteur", "autre" })
            db.Users.Add(new AppUser { Id=id,UserName=id,DateOfBirth=new(2000,1,1),Timezone="UTC",TargetSleepHours=8,Goal="Test" });
        db.SaveChanges();
        admin = new(db,clock); publications = new(db,clock);
    }

    [Fact]
    public async Task Publier_un_article_planifie_le_rend_visible_immediatement_une_seule_fois()
    {
        var article = new Article { AuthorUserId="auteur", TypeId=1, Title="Planifié", Slug="planifie-maintenant",
            Summary="s", Body="b", Status=sleeptracker.Enums.ArticleStatus.Published, PublishedAt=clock.Now.UtcDateTime.AddDays(3) };
        db.Articles.Add(article);
        await db.SaveChangesAsync();
        Assert.Null(await publications.GetBySlugAsync(article.Slug));
        Assert.True(await admin.SetPublishedAsync(article.Id,true,actorId:"auteur"));
        Assert.Equal(clock.Now.UtcDateTime,article.PublishedAt);
        Assert.NotNull(await publications.GetBySlugAsync(article.Slug));
        Assert.True(await admin.SetPublishedAsync(article.Id,true,actorId:"auteur"));
        Assert.Equal(1,await db.AuditLogs.CountAsync(a=>a.Action==sleeptracker.Enums.AuditAction.PublishArticle));
    }

    [Fact]
    public async Task Brouillon_tags_dedupliques_et_absence_des_pages_publiques()
    {
        Assert.Equal(ArticleSaveStatus.Saved,(await admin.SaveAsync("auteur",Draft)).Status);
        var article = Assert.Single(await admin.GetListAsync());
        Assert.Equal("l-ete-et-le-sommeil",article.Slug);
        Assert.Equal(new[]{"repos","routine"},article.Tags);
        Assert.Null(article.PublishedAt);
        Assert.Empty((await publications.GetListAsync(null,null)).Articles);
        Assert.Null(await publications.GetBySlugAsync(article.Slug));
    }

    [Fact]
    public async Task Publication_et_depublication_sans_redater_un_article_deja_publie()
    {
        await admin.SaveAsync("auteur",Draft);
        var a=Assert.Single(await admin.GetListAsync());
        Assert.True(await admin.SetPublishedAsync(a.Id,true));
        var published=await publications.GetBySlugAsync(a.Slug);
        Assert.NotNull(published);
        Assert.Equal(clock.Now.UtcDateTime,published.PublishedAt);
        clock.Now=clock.Now.AddDays(1);
        await admin.SetPublishedAsync(a.Id,true);
        Assert.Equal(published.PublishedAt,(await admin.GetAsync(a.Id))!.PublishedAt);
        await admin.SetPublishedAsync(a.Id,false);
        Assert.Null(await publications.GetBySlugAsync(a.Slug));
        Assert.Empty((await publications.GetListAsync(null,null)).Articles);
    }

    [Fact]
    public async Task Edition_conserve_auteur_publication_et_remplace_les_tags()
    {
        await admin.SaveAsync("auteur",Draft);
        var a=Assert.Single(await admin.GetListAsync());
        await admin.SetPublishedAsync(a.Id,true);
        var result=await admin.SaveAsync("autre",Draft with { Id=a.Id,Title="Autre titre",Slug="slug-modifie",Tags=["routine","nouveau"] });
        Assert.Equal(ArticleSaveStatus.Saved,result.Status);
        db.ChangeTracker.Clear();
        var edited=(await admin.GetAsync(a.Id))!;
        Assert.Equal("slug-modifie",edited.Slug);
        Assert.Equal(new[]{"nouveau","routine"},edited.Tags);
        Assert.Equal(clock.Now.UtcDateTime,edited.PublishedAt);
        Assert.Equal("auteur",(await db.Articles.SingleAsync()).AuthorUserId);
        Assert.Equal(3,await db.Tags.CountAsync());
        Assert.Equal(2,await db.ArticleTags.CountAsync());
    }

    [Fact]
    public async Task Doublon_refuse_sur_creation_et_modification_sans_ecriture_partielle()
    {
        await admin.SaveAsync("auteur",Draft);
        Assert.Equal(ArticleSaveStatus.DuplicateSlug,(await admin.SaveAsync("auteur",Draft with { Tags=["ne-pas-creer"] })).Status);
        await admin.SaveAsync("auteur",Draft with { Slug="autre" });
        var other=await db.Articles.SingleAsync(a=>a.Slug=="autre");
        var result=await admin.SaveAsync("auteur",Draft with { Id=other.Id });
        Assert.Equal(ArticleSaveStatus.DuplicateSlug,result.Status);
        Assert.Equal("Slug",Assert.Single(result.Errors).Field);
        Assert.Equal("autre",other.Slug);
        Assert.False(await db.Tags.AnyAsync(t=>t.Name=="ne-pas-creer"));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,abc")]
    [InlineData("/photo.jpg")]
    [InlineData("https://secret:password@example.com/image.jpg")]
    public async Task Image_non_http_ou_avec_identifiants_refusee(string url)
    {
        Assert.Equal(ArticleSaveStatus.InvalidInput,(await admin.SaveAsync("auteur",Draft with { CoverImageUrl=url })).Status);
        Assert.Empty(await admin.GetListAsync());
    }

    [Theory]
    [InlineData("/img/demo/articles/routine-du-soir.webp")]
    [InlineData("  /img/couverture.png ")]
    [InlineData("https://example.com/photo.jpg?l=800")]
    public async Task Couverture_locale_sous_img_ou_externe_http_acceptee(string url)
    {
        Assert.Equal(ArticleSaveStatus.Saved,(await admin.SaveAsync("auteur",Draft with { CoverImageUrl=url })).Status);
        Assert.Equal(url.Trim(),Assert.Single(await admin.GetListAsync()).CoverImageUrl);
    }

    [Theory]
    [InlineData("//example.com/img/a.webp")]
    [InlineData("/img/../appsettings.json")]
    [InlineData("/img/%2e%2e/appsettings.json")]
    [InlineData("/img\\a.webp")]
    [InlineData("/css/site.css")]
    [InlineData("img/a.webp")]
    public async Task Couverture_dangereuse_ou_hors_img_refusee(string url)
    {
        var result=await admin.SaveAsync("auteur",Draft with { CoverImageUrl=url });
        Assert.Equal(ArticleSaveStatus.InvalidInput,result.Status);
        Assert.Equal("CoverImageUrl",Assert.Single(result.Errors).Field);
        Assert.Empty(await admin.GetListAsync());
    }

    [Fact]
    public async Task Html_type_inconnu_et_longueurs_invalides_refuses_avant_ecriture()
    {
        var result=await admin.SaveAsync("auteur",Draft with { Title=new string('a',201), Summary=new string('s',1001), Slug="../x", TypeId=999, Body="<script>alert(1)</script>", Tags=[new string('t',101)] });
        Assert.Equal(ArticleSaveStatus.InvalidInput,result.Status);
        Assert.Equal(6,result.Errors.Count);
        Assert.Empty(await admin.GetListAsync());
        Assert.Empty(await db.Tags.ToListAsync());
    }

    [Fact]
    public async Task Suppression_retire_liaisons_et_preserve_tags_partages()
    {
        await admin.SaveAsync("auteur",Draft);
        var a=Assert.Single(await admin.GetListAsync());
        await admin.SaveAsync("auteur",Draft with { Slug="autre" });
        Assert.True(await admin.DeleteAsync(a.Id));
        Assert.Null(await admin.GetAsync(a.Id));
        Assert.Single(await admin.GetListAsync());
        Assert.Equal(2,await db.Tags.CountAsync());
        Assert.Equal(2,await db.ArticleTags.CountAsync());
    }

    [Fact]
    public async Task Identifiants_inconnus_et_annulation()
    {
        Assert.Equal(ArticleSaveStatus.NotFound,(await admin.SaveAsync("auteur",Draft with { Id=999 })).Status);
        Assert.Equal(ArticleSaveStatus.NotFound,(await admin.SaveAsync("absent",Draft)).Status);
        Assert.False(await admin.DeleteAsync(999));
        Assert.False(await admin.SetPublishedAsync(999,true));
        using var c=new CancellationTokenSource();c.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>admin.SaveAsync("auteur",Draft,c.Token));
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
