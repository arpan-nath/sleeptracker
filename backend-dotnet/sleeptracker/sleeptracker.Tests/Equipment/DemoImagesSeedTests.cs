using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Equipment;

// Données de démonstration illustrées (#97, #102) : chaque produit et chaque couverture pointe vers une image locale
// de wwwroot/img/demo/, présente dans le dépôt, pour une démo qui fonctionne hors ligne. Le seed reste idempotent :
// il remplit une image manquante (null ou blanche) mais ne remplace jamais une image choisie par un admin.
public sealed class DemoImagesSeedTests : IDisposable
{
    private const string AuthorId = "demo-author";
    private const string ManualAuthorId = "manual78-003";
    private const string OtherAuthorId = "autre";
    private const string AdminImage = "https://example.com/mon-image.jpg";
    private const string OtherLocalImage = "/img/autre.webp";

    // Slugs des articles de démonstration (DemoArticles), dans l'ordre de rotation du jeu manuel
    private static readonly string[] DemoArticleSlugs =
    [
        "heure-de-coucher-reguliere", "ecrans-avant-de-dormir", "routine-du-soir",
        "cafeine-et-sommeil", "chambre-propice-au-sommeil", "brouillon-sieste"
    ];

    private static string DemoCover(string slug) => $"/img/demo/articles/{slug}.webp";

    // Image attendue pour un produit du jeu manuel, selon sa catégorie (Id de ReferenceData)
    private static readonly Dictionary<int, string> CategoryImages = new()
    {
        [1] = "/img/demo/materiel/masque-de-nuit.webp",               // Accessoire
        [2] = "/img/demo/materiel/oreiller-memoire-de-forme.webp",    // Literie
        [3] = "/img/demo/materiel/diffuseur-huiles-essentielles.webp", // Aromathérapie
        [4] = "/img/demo/materiel/rideaux-occultants.webp",           // Environnement
        [5] = "/img/demo/materiel/reveil-lumineux.webp",              // Réveil
        [6] = "/img/demo/materiel/tisane-du-soir.webp"                // Complément
    };
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;

    public DemoImagesSeedTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Users.Add(NewUser(AuthorId));
        db.SaveChanges();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private static AppUser NewUser(string id) => new()
    {
        Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@test", TargetSleepHours = 8,
        DateOfBirth = new(2000, 1, 1), Timezone = "UTC", Goal = "Test", SecurityStamp = "initial"
    };

    // Reproduit les lignes créées par ManualTestData.SeedAsync (sans image) : 18 produits et 24 articles.
    // otherAuthorSlug : numéro d'article écrit par un autre auteur sous le même slug (le slug est unique).
    private async Task SeedManualLikeDataAsync(int? otherAuthorSlug = null)
    {
        db.Users.AddRange(NewUser(ManualAuthorId), NewUser(OtherAuthorId));
        var categories = await db.EquipmentCategories.Select(c => c.Id).Order().ToArrayAsync();
        for (var i = 1; i <= 18; i++)
            db.Equipment.Add(new() { Name = $"Démonstration {i:00} — Accessoire de repos",
                Description = "Produit fictif pour tester le catalogue et les actions administratives.",
                AffiliateUrl = $"https://example.com/demo-{i}", CategoryId = categories[i % categories.Length],
                DisplayOrder = 100 + i, AffiliateClickCount = i * 7 });
        var types = await db.ArticleTypes.Select(t => t.Id).Order().ToArrayAsync();
        for (var i = 1; i <= 24; i++)
        {
            var status = (i % 4) switch { 0 => ArticleStatus.Draft, 1 => ArticleStatus.Published, 2 => ArticleStatus.Submitted, _ => ArticleStatus.Rejected };
            db.Articles.Add(new() { AuthorUserId = i == otherAuthorSlug ? OtherAuthorId : ManualAuthorId,
                Slug = $"demonstration-manuelle-78-{i:00}", Title = $"Démonstration {i:00} — Sommeil et habitudes",
                Summary = "Contenu fictif.", Body = "Contenu fictif.", TypeId = types[i % types.Length], Status = status,
                RequiresReview = true, SubmissionToken = status == ArticleStatus.Submitted ? Guid.NewGuid().ToString("N") : null,
                PublishedAt = status == ArticleStatus.Published ? DateTime.UtcNow.AddDays(-i) : null,
                RejectionReason = status == ArticleStatus.Rejected ? "Démonstration" : null });
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    // Photographie de la base : Id → image, pour comparer deux passages du seed
    private async Task<(Dictionary<int, string?> Equipment, Dictionary<int, string?> Articles)> SnapshotAsync()
    {
        db.ChangeTracker.Clear();
        return (await db.Equipment.ToDictionaryAsync(e => e.Id, e => e.ImageUrl),
            await db.Articles.ToDictionaryAsync(a => a.Id, a => a.CoverImageUrl));
    }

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
    public async Task Relancer_le_seed_du_materiel_ne_duplique_rien_et_remplit_une_image_manquante()
    {
        await DemoEquipment.SeedAsync(db);
        var products = await db.Equipment.OrderBy(e => e.DisplayOrder).Take(2).ToListAsync();
        var expected = products.ToDictionary(p => p.Id, p => p.ImageUrl);
        products[0].ImageUrl = null;
        products[1].ImageUrl = "  ";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoEquipment.SeedAsync(db);
        db.ChangeTracker.Clear();

        Assert.Equal(8, await db.Equipment.CountAsync());
        foreach (var (id, image) in expected)
            Assert.Equal(image, (await db.Equipment.SingleAsync(e => e.Id == id)).ImageUrl);
    }

    [Fact]
    public async Task Relancer_le_seed_du_materiel_garde_l_image_choisie_par_un_admin()
    {
        await DemoEquipment.SeedAsync(db);
        var products = await db.Equipment.OrderBy(e => e.DisplayOrder).Take(2).ToListAsync();
        products[0].ImageUrl = AdminImage;
        products[1].ImageUrl = OtherLocalImage;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoEquipment.SeedAsync(db);
        db.ChangeTracker.Clear();

        Assert.Equal(8, await db.Equipment.CountAsync());
        Assert.Equal(AdminImage, (await db.Equipment.SingleAsync(e => e.Id == products[0].Id)).ImageUrl);
        Assert.Equal(OtherLocalImage, (await db.Equipment.SingleAsync(e => e.Id == products[1].Id)).ImageUrl);
    }

    [Fact]
    public async Task Chaque_article_de_demo_brouillon_compris_a_sa_propre_couverture_locale()
    {
        await DemoArticles.SeedAsync(db, AuthorId);

        var articles = await db.Articles.ToListAsync();
        Assert.Equal(DemoArticleSlugs.Order(), articles.Select(a => a.Slug).Order());
        foreach (var article in articles)
        {
            Assert.Equal(DemoCover(article.Slug), article.CoverImageUrl);
            AssertLocalImageExists(article.CoverImageUrl, "articles");
        }
        Assert.Equal(articles.Count, articles.Select(a => a.CoverImageUrl).Distinct().Count());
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
    public async Task Relancer_le_seed_des_articles_ne_duplique_rien_et_remplit_une_couverture_manquante()
    {
        await DemoArticles.SeedAsync(db, AuthorId);
        var count = await db.Articles.CountAsync();
        var tagCount = await db.Tags.CountAsync();
        var cafeine = await db.Articles.SingleAsync(a => a.Slug == "cafeine-et-sommeil");
        var routine = await db.Articles.SingleAsync(a => a.Slug == "heure-de-coucher-reguliere");
        cafeine.CoverImageUrl = null;
        routine.CoverImageUrl = "  ";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoArticles.SeedAsync(db, AuthorId);
        db.ChangeTracker.Clear();

        Assert.Equal(count, await db.Articles.CountAsync());
        Assert.Equal(tagCount, await db.Tags.CountAsync());
        Assert.Equal(DemoCover("cafeine-et-sommeil"), (await db.Articles.SingleAsync(a => a.Id == cafeine.Id)).CoverImageUrl);
        Assert.Equal(DemoCover("heure-de-coucher-reguliere"), (await db.Articles.SingleAsync(a => a.Id == routine.Id)).CoverImageUrl);
    }

    [Fact]
    public async Task Relancer_le_seed_des_articles_garde_la_couverture_choisie_par_un_admin()
    {
        await DemoArticles.SeedAsync(db, AuthorId);
        var count = await db.Articles.CountAsync();
        var tagCount = await db.Tags.CountAsync();
        var routine = await db.Articles.SingleAsync(a => a.Slug == "routine-du-soir");
        var ecrans = await db.Articles.SingleAsync(a => a.Slug == "ecrans-avant-de-dormir");
        routine.CoverImageUrl = AdminImage;
        ecrans.CoverImageUrl = OtherLocalImage;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoArticles.SeedAsync(db, AuthorId);
        db.ChangeTracker.Clear();

        Assert.Equal(count, await db.Articles.CountAsync());
        Assert.Equal(tagCount, await db.Tags.CountAsync());
        Assert.Equal(AdminImage, (await db.Articles.SingleAsync(a => a.Id == routine.Id)).CoverImageUrl);
        Assert.Equal(OtherLocalImage, (await db.Articles.SingleAsync(a => a.Id == ecrans.Id)).CoverImageUrl);
    }

    [Fact]
    public async Task Lancer_les_seeds_trois_fois_donne_les_memes_lignes_et_les_memes_images()
    {
        var snapshots = new List<(Dictionary<int, string?> Equipment, Dictionary<int, string?> Articles)>();
        for (var run = 0; run < 3; run++)
        {
            await DemoEquipment.SeedAsync(db);
            await DemoArticles.SeedAsync(db, AuthorId);
            snapshots.Add(await SnapshotAsync());
        }

        Assert.Equal(8, snapshots[0].Equipment.Count);
        Assert.Equal(DemoArticleSlugs.Length, snapshots[0].Articles.Count);
        foreach (var snapshot in snapshots.Skip(1))
        {
            Assert.Equal(snapshots[0].Equipment, snapshot.Equipment);
            Assert.Equal(snapshots[0].Articles, snapshot.Articles);
        }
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

    [Fact]
    public async Task Completer_les_images_du_jeu_manuel_donne_a_chaque_produit_l_image_de_sa_categorie()
    {
        await SeedManualLikeDataAsync();

        await ManualTestData.FillMissingImagesAsync(db);
        db.ChangeTracker.Clear();

        var products = await db.Equipment.ToListAsync();
        Assert.Equal(18, products.Count);
        foreach (var product in products)
        {
            Assert.Equal(CategoryImages[product.CategoryId], product.ImageUrl);
            AssertLocalImageExists(product.ImageUrl, "materiel");
        }
        // La rotation i % 6 couvre les six catégories, donc les six images
        Assert.Equal(CategoryImages.Count, products.Select(p => p.ImageUrl).Distinct().Count());
    }

    [Fact]
    public async Task Completer_les_images_du_jeu_manuel_donne_a_chaque_article_une_couverture_d_article_de_demo()
    {
        await SeedManualLikeDataAsync();

        await ManualTestData.FillMissingImagesAsync(db);
        db.ChangeTracker.Clear();

        var covers = DemoArticleSlugs.Select(slug => (string?)DemoCover(slug)).ToHashSet();
        var articles = await db.Articles.Where(a => a.AuthorUserId == ManualAuthorId).ToListAsync();
        Assert.Equal(24, articles.Count);
        foreach (var article in articles)
        {
            Assert.Contains(article.CoverImageUrl, covers);
            AssertLocalImageExists(article.CoverImageUrl, "articles");
        }
        // Rotation sur les six couvertures : chacune est utilisée
        Assert.Equal(covers.Count, articles.Select(a => a.CoverImageUrl).Distinct().Count());
    }

    [Fact]
    public async Task Completer_les_images_du_jeu_manuel_garde_une_image_choisie_par_un_admin()
    {
        await SeedManualLikeDataAsync();
        var adminProduct = await db.Equipment.SingleAsync(e => e.AffiliateUrl == "https://example.com/demo-3");
        var blankProduct = await db.Equipment.SingleAsync(e => e.AffiliateUrl == "https://example.com/demo-4");
        var adminArticle = await db.Articles.SingleAsync(a => a.Slug == "demonstration-manuelle-78-07");
        var blankArticle = await db.Articles.SingleAsync(a => a.Slug == "demonstration-manuelle-78-08");
        adminProduct.ImageUrl = AdminImage;
        blankProduct.ImageUrl = "  ";
        adminArticle.CoverImageUrl = OtherLocalImage;
        blankArticle.CoverImageUrl = " ";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await ManualTestData.FillMissingImagesAsync(db);
        db.ChangeTracker.Clear();

        Assert.Equal(AdminImage, (await db.Equipment.SingleAsync(e => e.Id == adminProduct.Id)).ImageUrl);
        Assert.Equal(OtherLocalImage, (await db.Articles.SingleAsync(a => a.Id == adminArticle.Id)).CoverImageUrl);
        // Une image blanche compte comme manquante : elle est remplie
        Assert.Equal(CategoryImages[blankProduct.CategoryId], (await db.Equipment.SingleAsync(e => e.Id == blankProduct.Id)).ImageUrl);
        AssertLocalImageExists((await db.Articles.SingleAsync(a => a.Id == blankArticle.Id)).CoverImageUrl, "articles");
    }

    [Fact]
    public async Task Completer_les_images_du_jeu_manuel_ne_touche_que_les_elements_connus()
    {
        await SeedManualLikeDataAsync(otherAuthorSlug: 5);
        // Produit saisi à la main avec un lien du jeu, mais un autre nom ; article du compte manuel hors du jeu
        db.Equipment.Add(new() { Name = "Mon produit", Description = "Saisi à la main.",
            AffiliateUrl = "https://example.com/demo-1", CategoryId = 1, DisplayOrder = 1 });
        db.Equipment.Add(new() { Name = "Mon autre produit", Description = "Saisi à la main.",
            AffiliateUrl = "https://example.com/autre", CategoryId = 2, DisplayOrder = 2 });
        db.Articles.Add(new() { AuthorUserId = ManualAuthorId, Slug = "mon-article", Title = "Mon article",
            Summary = "Résumé", Body = "Contenu", TypeId = 1, Status = ArticleStatus.Draft });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await ManualTestData.FillMissingImagesAsync(db);
        db.ChangeTracker.Clear();

        Assert.Null((await db.Equipment.SingleAsync(e => e.Name == "Mon produit")).ImageUrl);
        Assert.Null((await db.Equipment.SingleAsync(e => e.Name == "Mon autre produit")).ImageUrl);
        Assert.Null((await db.Articles.SingleAsync(a => a.Slug == "mon-article")).CoverImageUrl);
        var otherAuthor = await db.Articles.SingleAsync(a => a.Slug == "demonstration-manuelle-78-05");
        Assert.Equal(OtherAuthorId, otherAuthor.AuthorUserId);
        Assert.Null(otherAuthor.CoverImageUrl);
        // Les éléments du jeu, eux, ont bien été complétés
        Assert.Equal(CategoryImages[2], (await db.Equipment.SingleAsync(e => e.AffiliateUrl == "https://example.com/demo-1"
            && e.Name == "Démonstration 01 — Accessoire de repos")).ImageUrl);
        Assert.DoesNotContain(await db.Articles.Where(a => a.AuthorUserId == ManualAuthorId && a.Slug != "mon-article").ToListAsync(),
            a => string.IsNullOrWhiteSpace(a.CoverImageUrl));
    }

    [Fact]
    public async Task Completer_les_images_du_jeu_manuel_deux_fois_ne_change_rien()
    {
        await SeedManualLikeDataAsync();

        await ManualTestData.FillMissingImagesAsync(db);
        var first = await SnapshotAsync();
        await ManualTestData.FillMissingImagesAsync(db);
        var second = await SnapshotAsync();

        Assert.Equal(18, second.Equipment.Count);
        Assert.Equal(24, second.Articles.Count);
        Assert.DoesNotContain(first.Equipment.Values, string.IsNullOrWhiteSpace);
        Assert.DoesNotContain(first.Articles.Values, string.IsNullOrWhiteSpace);
        Assert.Equal(first.Equipment, second.Equipment);
        Assert.Equal(first.Articles, second.Articles);
    }
}
