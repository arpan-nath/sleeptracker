// ArticleService et ArticleBodyParser : seuls les articles publiés sont visibles, filtres, slug, articles liés,
// et corps découpé en texte brut (jamais de HTML interprété). EF Core sur SQLite en mémoire.
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Articles;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Articles;

public sealed class ArticleServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _dbOptions;

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public ArticleServiceTests()
    {
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        using var db = NewDb();
        db.Database.EnsureCreated(); // types 1 Conseil, 2 Témoignage, 3 Science (ReferenceData)
        db.Users.Add(new AppUser
        {
            Id = "author", UserName = "author", Email = "author@test", Timezone = "UTC",
            TargetSleepHours = 8, Goal = "", DateOfBirth = new DateOnly(2000, 1, 1)
        });
        var routine = new Tag { Name = "routine" };
        var light = new Tag { Name = "lumière" };
        var draftOnly = new Tag { Name = "brouillon" };
        db.Articles.AddRange(
            Article("a-conseil", 1, Now.AddDays(-1), routine),
            Article("b-science", 3, Now.AddDays(-2), light),
            Article("c-temoignage", 2, Now.AddDays(-3), routine, light),
            Article("d-futur", 1, Now.AddDays(1), routine),
            Article("e-brouillon", 1, null, draftOnly));
        db.SaveChanges();
    }

    private static Article Article(string slug, int type, DateTimeOffset? publishedAt, params Tag[] tags)
    {
        var article = new Article
        {
            AuthorUserId = "author", Slug = slug, Title = slug.ToUpperInvariant(), TypeId = type, Summary = $"Résumé {slug}",
            Body = "Texte", PublishedAt = publishedAt?.UtcDateTime,
            Status = publishedAt is null ? sleeptracker.Enums.ArticleStatus.Draft : sleeptracker.Enums.ArticleStatus.Published
        };
        foreach (var tag in tags)
            article.ArticleTags.Add(new ArticleTag { Tag = tag });
        return article;
    }

    public void Dispose() => _connection.Dispose();

    private ApplicationDbContext NewDb() => new SqliteApplicationDbContext(_dbOptions);

    private async Task<T> With<T>(Func<ArticleService, Task<T>> action)
    {
        await using var db = NewDb();
        return await action(new ArticleService(db, new FixedTime(Now)));
    }

    private async Task<int> TagIdAsync(string name)
    {
        await using var db = NewDb();
        return await db.Tags.Where(t => t.Name == name).Select(t => t.Id).SingleAsync();
    }

    [Fact]
    public async Task Seuls_les_articles_publies_sont_listes_du_plus_recent_au_plus_ancien()
    {
        var list = await With(s => s.GetListAsync(null, null));

        Assert.Equal(["a-conseil", "b-science", "c-temoignage"], list.Articles.Select(a => a.Slug));
        Assert.Equal(3, list.Types.Count);
        // Le tag du seul brouillon n'est pas proposé dans les filtres (ni un type sans article publié, voir plus bas)
        Assert.Equal(["lumière", "routine"], list.Tags.Select(t => t.Name));
    }

    [Fact]
    public async Task Un_type_sans_article_publie_n_est_pas_propose()
    {
        // Seul l'article de type Science (3) est publié ; les types 1 et 2 n'ont que des brouillons ou des articles futurs
        await using (var db = NewDb())
        {
            foreach (var article in db.Articles.Where(a => a.TypeId != 3))
                article.PublishedAt = null;
            await db.SaveChangesAsync();
        }

        Assert.Equal([3], (await With(s => s.GetListAsync(null, null))).Types.Select(t => t.Id));
    }

    [Fact]
    public async Task Filtres_par_type_et_par_tag()
    {
        var routine = await TagIdAsync("routine");

        Assert.Equal(["a-conseil"], (await With(s => s.GetListAsync(1, null))).Articles.Select(a => a.Slug));
        Assert.Equal(["a-conseil", "c-temoignage"], (await With(s => s.GetListAsync(null, routine))).Articles.Select(a => a.Slug));
        Assert.Empty((await With(s => s.GetListAsync(3, routine))).Articles);
    }

    [Fact]
    public async Task Un_filtre_inconnu_est_ignore()
    {
        var list = await With(s => s.GetListAsync(999, 999));

        Assert.Equal((null, null, 3), (list.TypeId, list.TagId, list.Articles.Count));
    }

    [Theory]
    [InlineData("inconnu")]
    [InlineData("d-futur")]
    [InlineData("e-brouillon")]
    public async Task Un_slug_inconnu_ou_non_publie_ne_renvoie_rien(string slug)
    {
        Assert.Null(await With(s => s.GetBySlugAsync(slug)));
    }

    [Fact]
    public async Task Detail_avec_ses_tags_et_ses_articles_lies()
    {
        var article = await With(s => s.GetBySlugAsync("c-temoignage"));

        Assert.NotNull(article);
        Assert.Equal(["lumière", "routine"], article.Tags.Select(t => t.Name));
        // Lié : même type ou un tag en commun, publié, sans lui-même ; jamais le futur ni le brouillon
        Assert.Equal(["a-conseil", "b-science"], article.Related.Select(a => a.Slug));
    }

    [Fact]
    public void Le_corps_est_decoupe_en_texte_brut_sans_interpreter_le_HTML()
    {
        var blocks = ArticleBodyParser.Parse("""
            Premier <b>paragraphe</b>
            sur deux lignes.

            ## Un titre
            - un
            - <script>alert(1)</script>
            Fin.
            """);

        Assert.Equal(
            [ArticleBlockKind.Paragraph, ArticleBlockKind.Heading, ArticleBlockKind.List, ArticleBlockKind.Paragraph],
            blocks.Select(b => b.Kind));
        Assert.Equal("Premier <b>paragraphe</b> sur deux lignes.", blocks[0].Text);
        Assert.Equal("Un titre", blocks[1].Text);
        Assert.Equal(["un", "<script>alert(1)</script>"], blocks[2].Items);
        Assert.Empty(ArticleBodyParser.Parse("   "));
    }

    [Fact]
    public async Task ToggleLike_bascule_le_jaime_et_refuse_brouillon_ou_inconnu()
    {
        var first = await With(s => s.ToggleLikeAsync("a-conseil", "author"));
        Assert.NotNull(first);
        Assert.True(first.Liked);
        Assert.Equal(1, first.LikeCount);

        var detail = await With(s => s.GetBySlugAsync("a-conseil", default, "author"));
        Assert.NotNull(detail);
        Assert.True(detail.LikedByCurrentUser);
        Assert.Equal(1, detail.LikeCount);

        var list = await With(s => s.GetListAsync(null, null, default, "author"));
        var summary = Assert.Single(list.Articles, a => a.Slug == "a-conseil");
        Assert.True(summary.LikedByCurrentUser);
        Assert.Equal(1, summary.LikeCount);

        var second = await With(s => s.ToggleLikeAsync("a-conseil", "author"));
        Assert.NotNull(second);
        Assert.False(second.Liked);
        Assert.Equal(0, second.LikeCount);

        Assert.Null(await With(s => s.ToggleLikeAsync("e-brouillon", "author")));
        Assert.Null(await With(s => s.ToggleLikeAsync("d-futur", "author")));
        Assert.Null(await With(s => s.ToggleLikeAsync("inconnu", "author")));
    }

    [Fact]
    public async Task Commentaires_creation_validation_format_auteur_et_suppression()
    {
        await using (var db = NewDb())
        {
            db.Users.Add(new AppUser
            {
                Id = "reader", UserName = "sophie.martin@example.com", Email = "sophie.martin@example.com",
                Timezone = "UTC", TargetSleepHours = 8, Goal = "", DateOfBirth = new DateOnly(2000, 1, 1)
            });
            await db.SaveChangesAsync();
        }

        var empty = await With(s => s.AddCommentAsync("a-conseil", "reader", "   "));
        Assert.Equal(ArticleCommentSaveStatus.InvalidInput, empty.Status);
        Assert.Single(empty.ValidationErrors, e => e.Code == "required");

        var tooLong = await With(s => s.AddCommentAsync("a-conseil", "reader", new string('a', ArticleService.MaxCommentLength + 1)));
        Assert.Equal(ArticleCommentSaveStatus.InvalidInput, tooLong.Status);
        Assert.Single(tooLong.ValidationErrors, e => e.Code == "too_long");

        var draft = await With(s => s.AddCommentAsync("e-brouillon", "reader", "Bonjour"));
        Assert.Equal(ArticleCommentSaveStatus.NotFound, draft.Status);

        var created = await With(s => s.AddCommentAsync("a-conseil", "reader", "  Très utile pour ma routine.  "));
        Assert.Equal(ArticleCommentSaveStatus.Created, created.Status);
        Assert.NotNull(created.Comment);
        Assert.Equal("Sophie Martin", created.Comment.AuthorName);
        Assert.DoesNotContain("@", created.Comment.AuthorName);
        Assert.Equal("Très utile pour ma routine.", created.Comment.Content);
        Assert.True(created.Comment.CanDelete);

        // Un autre utilisateur voit le commentaire sans pouvoir le supprimer
        var detailForOther = await With(s => s.GetBySlugAsync("a-conseil", default, "author"));
        var listed = Assert.Single(detailForOther!.CommentList);
        Assert.False(listed.CanDelete);

        Assert.Equal(ArticleCommentDeleteStatus.Forbidden,
            await With(s => s.DeleteCommentAsync("a-conseil", created.Comment.Id, "author")));

        // L'auteur peut supprimer son commentaire
        Assert.Equal(ArticleCommentDeleteStatus.Deleted,
            await With(s => s.DeleteCommentAsync("a-conseil", created.Comment.Id, "reader")));

        var afterDelete = await With(s => s.GetBySlugAsync("a-conseil", default, "reader"));
        Assert.Empty(afterDelete!.CommentList);

        // Un modérateur autorisé peut supprimer le commentaire d'un autre utilisateur
        var second = await With(s => s.AddCommentAsync("a-conseil", "reader", "Second commentaire"));
        Assert.Equal(ArticleCommentDeleteStatus.Deleted,
            await With(s => s.DeleteCommentAsync("a-conseil", second.Comment!.Id, "author", canModerate: true)));
    }
}
