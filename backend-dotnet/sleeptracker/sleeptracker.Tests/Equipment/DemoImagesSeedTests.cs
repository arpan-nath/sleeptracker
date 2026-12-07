using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.Models;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Equipment;

// Données de démonstration illustrées (#97) : chaque produit et chaque couverture pointe vers une image locale
// de wwwroot/img/demo/, présente dans le dépôt, pour une démo qui fonctionne hors ligne. Le seed reste idempotent.
public sealed class DemoImagesSeedTests : IDisposable
{
    private const string AuthorId = "demo-author";
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;

    public DemoImagesSeedTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Users.Add(new AppUser
        {
            Id = AuthorId, UserName = "demo", NormalizedUserName = "DEMO", Email = "demo@test", TargetSleepHours = 8,
            DateOfBirth = new(2000, 1, 1), Timezone = "UTC", Goal = "Test", SecurityStamp = "initial"
        });
        db.SaveChanges();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private static string WwwRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "sleeptracker", "wwwroot");
            if (Directory.Exists(Path.Combine(candidate, "img")))
                return candidate;
        }
        throw new InvalidOperationException("Dossier wwwroot introuvable : lancer les tests depuis une copie complète du dépôt.");
    }

    private static void AssertLocalImageExists(string? url, string folder)
    {
        Assert.False(string.IsNullOrWhiteSpace(url), "Image manquante");
        Assert.StartsWith($"/img/demo/{folder}/", url);
        Assert.DoesNotContain("..", url);
        var path = Path.Combine(WwwRoot(), url!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"Fichier introuvable : {path}");
        Assert.InRange(new FileInfo(path).Length, 1_000, 150 * 1024);
    }

    [Fact]
    public void Les_images_des_produits_ont_le_nom_du_produit_comme_texte_alternatif_en_Razor_et_en_React()
    {
        var root = Path.GetFullPath(Path.Combine(WwwRoot(), "..", "..", "..", ".."));
        var razor = File.ReadAllText(Path.Combine(root, "backend-dotnet", "sleeptracker", "sleeptracker", "Views", "Equipment", "Index.cshtml"));
        var react = File.ReadAllText(Path.Combine(root, "frontend-react", "src", "equipment", "Equipment.tsx"));

        Assert.Contains("st-product__image\" src=\"@image\" alt=\"@item.Name\"", razor);
        Assert.Contains("st-product__image\" src={item.imageUrl} alt={item.name}", react);
    }

    [Fact]
    public async Task Chaque_produit_de_demo_a_une_image_locale_existante()
    {
        await DemoEquipment.SeedAsync(db);

        var products = await db.Equipment.ToListAsync();
        Assert.Equal(8, products.Count);
        foreach (var product in products)
            AssertLocalImageExists(product.ImageUrl, "materiel");
        Assert.Equal(products.Count, products.Select(p => p.ImageUrl).Distinct().Count());
    }

    [Fact]
    public async Task Relancer_le_seed_du_materiel_ne_duplique_rien_et_remet_l_image()
    {
        await DemoEquipment.SeedAsync(db);
        var first = await db.Equipment.OrderBy(e => e.DisplayOrder).FirstAsync();
        var expected = first.ImageUrl;
        first.ImageUrl = "https://example.com/ancienne.jpg";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoEquipment.SeedAsync(db);
        db.ChangeTracker.Clear();

        Assert.Equal(8, await db.Equipment.CountAsync());
        Assert.Equal(expected, (await db.Equipment.SingleAsync(e => e.Id == first.Id)).ImageUrl);
    }

    [Fact]
    public async Task Les_couvertures_des_articles_de_demo_sont_locales_et_existent()
    {
        await DemoArticles.SeedAsync(db, AuthorId);

        var covered = await db.Articles.Where(a => a.CoverImageUrl != null).ToListAsync();
        Assert.True(covered.Count >= 3, "Au moins trois articles de démonstration doivent avoir une couverture");
        foreach (var article in covered)
            AssertLocalImageExists(article.CoverImageUrl, "articles");
        // Aucune couverture ne doit plus dépendre d'un site externe
        Assert.DoesNotContain(await db.Articles.ToListAsync(),
            a => a.CoverImageUrl is { } url && url.Contains("://", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Relancer_le_seed_des_articles_ne_duplique_rien_et_met_la_couverture_a_jour()
    {
        await DemoArticles.SeedAsync(db, AuthorId);
        var count = await db.Articles.CountAsync();
        var tagCount = await db.Tags.CountAsync();
        var article = await db.Articles.FirstAsync(a => a.CoverImageUrl != null);
        var expected = article.CoverImageUrl;
        article.CoverImageUrl = "https://images.unsplash.com/ancienne-couverture.jpg";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoArticles.SeedAsync(db, AuthorId);
        db.ChangeTracker.Clear();

        Assert.Equal(count, await db.Articles.CountAsync());
        Assert.Equal(tagCount, await db.Tags.CountAsync());
        Assert.Equal(expected, (await db.Articles.SingleAsync(a => a.Id == article.Id)).CoverImageUrl);
    }

    [Fact]
    public async Task Le_seed_ne_touche_pas_un_article_d_un_autre_auteur_avec_le_meme_slug()
    {
        const string cover = "https://example.com/ma-couverture.jpg";
        db.Users.Add(new AppUser
        {
            Id = "autre", UserName = "autre", NormalizedUserName = "AUTRE", Email = "autre@test", TargetSleepHours = 8,
            DateOfBirth = new(2000, 1, 1), Timezone = "UTC", Goal = "Test", SecurityStamp = "initial"
        });
        db.Articles.Add(new Article
        {
            AuthorUserId = "autre", Slug = "routine-du-soir", Title = "Écrit à la main", TypeId = 1,
            Summary = "Résumé", Body = "Contenu", CoverImageUrl = cover
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoArticles.SeedAsync(db, AuthorId);
        db.ChangeTracker.Clear();

        Assert.Equal(cover, (await db.Articles.SingleAsync()).CoverImageUrl);
    }

    [Fact]
    public async Task Le_seed_des_articles_ne_recree_pas_un_article_supprime()
    {
        await DemoArticles.SeedAsync(db, AuthorId);
        var removed = await db.Articles.FirstAsync(a => a.CoverImageUrl != null);
        db.Articles.Remove(removed);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var count = await db.Articles.CountAsync();

        await DemoArticles.SeedAsync(db, AuthorId);

        Assert.Equal(count, await db.Articles.CountAsync());
    }
}
