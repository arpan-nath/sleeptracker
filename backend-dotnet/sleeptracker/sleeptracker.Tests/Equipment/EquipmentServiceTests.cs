// EquipmentService : tri par DisplayOrder, filtre par catégorie, catégories proposées, filtre inconnu.
// EF Core sur SQLite en mémoire (catégories 1 Accessoire … 6 Complément créées par ReferenceData).
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Equipment;

public sealed class EquipmentServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _dbOptions;

    public EquipmentServiceTests()
    {
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        using var db = NewDb();
        db.Database.EnsureCreated();
        db.Equipment.AddRange(
            // D est inséré avant C, avec le même ordre : seul le tri secondaire par nom les remet dans l'ordre
            Item("D", category: 2, order: 30),
            Item("A", category: 1, order: 20),
            Item("B", category: 1, order: 10),
            Item("C", category: 2, order: 30));
        db.SaveChanges();
    }

    private static Models.Equipment Item(string name, int category, int order) => new()
    {
        Name = name, CategoryId = category, DisplayOrder = order, Description = $"Description {name}",
        AffiliateUrl = $"https://www.example.com/{name}"
    };

    public void Dispose() => _connection.Dispose();

    private ApplicationDbContext NewDb() => new SqliteApplicationDbContext(_dbOptions);

    private async Task<sleeptracker.DTOs.Equipment.EquipmentListDto> GetAsync(int? categoryId)
    {
        await using var db = NewDb();
        return await new EquipmentService(db, NullLogger<EquipmentService>.Instance).GetListAsync(categoryId);
    }

    private async Task<sleeptracker.DTOs.Equipment.EquipmentListDto> GetByCategoriesAsync(IEnumerable<int>? categoryIds)
    {
        await using var db = NewDb();
        return await new EquipmentService(db, NullLogger<EquipmentService>.Instance).GetListByCategoriesAsync(categoryIds);
    }

    [Fact]
    public async Task Produits_tries_par_ordre_d_affichage_puis_par_nom()
    {
        var list = await GetAsync(null);

        Assert.Equal(["B", "A", "C", "D"], list.Items.Select(i => i.Name));
        // Seules les catégories qui ont des produits sont proposées, par nom : Accessoire (1) puis Literie (2)
        Assert.Equal([1, 2], list.Categories.Select(c => c.Id));
    }

    [Fact]
    public async Task Filtre_par_categorie()
    {
        var list = await GetAsync(2);

        Assert.Equal(2, list.CategoryId);
        Assert.Equal(["C", "D"], list.Items.Select(i => i.Name));
        Assert.All(list.Items, i => Assert.Equal(2, i.Category.Id));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("/relatif")]
    [InlineData("")]
    public async Task Un_produit_sans_lien_http_valide_n_est_pas_propose(string url)
    {
        await using (var db = NewDb())
        {
            db.Equipment.Add(new Models.Equipment { Name = "Piège", CategoryId = 1, DisplayOrder = 1, Description = "x", AffiliateUrl = url });
            await db.SaveChangesAsync();
        }

        var list = await GetAsync(null);

        Assert.DoesNotContain(list.Items, i => i.Name == "Piège");
        Assert.All(list.Items, i => Assert.StartsWith("https://", i.AffiliateUrl));
    }

    [Theory]
    [InlineData(6)]   // catégorie existante sans produit
    [InlineData(999)] // catégorie inconnue
    public async Task Un_filtre_sans_produit_ou_inconnu_est_ignore(int categoryId)
    {
        var list = await GetAsync(categoryId);

        Assert.Null(list.CategoryId);
        Assert.Empty(list.SelectedCategoryIds);
        Assert.Equal(4, list.Items.Count);
    }

    [Fact]
    public async Task Filtre_par_plusieurs_categories_combine_les_produits_dans_l_ordre()
    {
        await using (var db = NewDb())
        {
            db.Equipment.Add(Item("E", category: 3, order: 5));
            await db.SaveChangesAsync();
        }

        var list = await GetByCategoriesAsync([1, 2]);

        Assert.Null(list.CategoryId);
        Assert.Equal([1, 2], list.SelectedCategoryIds);
        Assert.Equal(["B", "A", "C", "D"], list.Items.Select(i => i.Name));
        Assert.DoesNotContain(list.Items, i => i.Category.Id == 3);
    }

    [Fact]
    public async Task Filtre_multi_categories_ignore_les_doublons_et_les_identifiants_inconnus()
    {
        var list = await GetByCategoriesAsync([2, 2, 999, 6]);

        Assert.Equal([2], list.SelectedCategoryIds);
        Assert.Equal(2, list.CategoryId);
        Assert.Equal(["C", "D"], list.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task Filtre_multi_categories_vide_ou_uniquement_inconnu_renvoie_tous_les_produits()
    {
        var empty = await GetByCategoriesAsync([]);
        var unknown = await GetByCategoriesAsync([6, 999]);

        Assert.Empty(empty.SelectedCategoryIds);
        Assert.Null(empty.CategoryId);
        Assert.Equal(4, empty.Items.Count);

        Assert.Empty(unknown.SelectedCategoryIds);
        Assert.Null(unknown.CategoryId);
        Assert.Equal(4, unknown.Items.Count);
    }

    [Fact]
    public async Task ToggleLike_bascule_le_jaime_et_ignore_produit_inconnu_ou_masque()
    {
        int itemId;
        int unsafeId;
        await using (var db = NewDb())
        {
            db.Users.Add(new AppUser
            {
                Id = "reader", UserName = "reader@test", Email = "reader@test", Timezone = "UTC",
                TargetSleepHours = 8, Goal = "", DateOfBirth = new DateOnly(2000, 1, 1)
            });
            var unsafeItem = new Models.Equipment
            {
                Name = "LienInvalide", CategoryId = 1, DisplayOrder = 99, Description = "x", AffiliateUrl = "javascript:alert(1)"
            };
            db.Equipment.Add(unsafeItem);
            await db.SaveChangesAsync();
            itemId = db.Equipment.Single(e => e.Name == "A").Id;
            unsafeId = unsafeItem.Id;
        }

        await using (var db = NewDb())
        {
            var service = new EquipmentService(db, NullLogger<EquipmentService>.Instance);
            var liked = await service.ToggleLikeAsync(itemId, "reader");
            Assert.NotNull(liked);
            Assert.True(liked.Liked);
            Assert.Equal(1, liked.LikeCount);

            var list = await service.GetListAsync(null, default, "reader");
            var item = Assert.Single(list.Items, i => i.Id == itemId);
            Assert.True(item.LikedByCurrentUser);
            Assert.Equal(1, item.LikeCount);

            var unliked = await service.ToggleLikeAsync(itemId, "reader");
            Assert.NotNull(unliked);
            Assert.False(unliked.Liked);
            Assert.Equal(0, unliked.LikeCount);

            Assert.Null(await service.ToggleLikeAsync(unsafeId, "reader"));
            Assert.Null(await service.ToggleLikeAsync(999999, "reader"));
        }
    }
}
