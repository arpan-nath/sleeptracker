// Nom et description des produits en anglais et en espagnol (#96) : affichage dans la langue d'interface, repli sur
// le français, enregistrement et retrait par l'admin, validation et recherche. EF Core sur SQLite en mémoire.
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Equipment;

public sealed class EquipmentTranslationTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminEquipmentService admin;
    private readonly EquipmentService equipment;

    private static SaveEquipmentCommand Mask => new(null, "Masque de nuit", "Bloque la lumière.", null,
        "https://example.com/masque", 1, 10, NameEn: "Sleep mask", DescriptionEn: "Blocks the light.");
    private static SaveEquipmentCommand Pillow => new(null, "Oreiller", "Housse lavable.", null,
        "https://example.com/oreiller", 2, 10, NameEs: "Almohada", DescriptionEs: "Funda lavable.");

    public EquipmentTranslationTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        admin = new(db);
        equipment = new(db, NullLogger<EquipmentService>.Instance);
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private async Task<IReadOnlyList<EquipmentItemDto>> PublicListAsync(string culture)
    {
        using var scope = CultureScope.Use(culture);
        return (await equipment.GetListAsync(null)).Items;
    }

    [Fact]
    public async Task Catalogue_public_dans_la_langue_choisie_avec_repli_sur_le_francais()
    {
        Assert.Equal(EquipmentSaveStatus.Saved, (await admin.SaveAsync(Mask)).Status);
        Assert.Equal(EquipmentSaveStatus.Saved, (await admin.SaveAsync(Pillow)).Status);

        // Même ordre d'affichage : le tri secondaire suit le nom affiché dans chaque langue
        var en = await PublicListAsync("en");
        Assert.Equal(["Oreiller", "Sleep mask"], en.Select(i => i.Name));
        Assert.Equal(["Housse lavable.", "Blocks the light."], en.Select(i => i.Description));

        var es = await PublicListAsync("es");
        Assert.Equal(["Almohada", "Masque de nuit"], es.Select(i => i.Name));
        Assert.Equal(["Funda lavable.", "Bloque la lumière."], es.Select(i => i.Description));

        // Langue réelle du contenu, pour l'attribut lang : le français de repli reste marqué « fr »
        Assert.Equal(["fr", "en"], en.Select(i => i.Language));
        Assert.Equal(["es", "fr"], es.Select(i => i.Language));
        Assert.Equal(["Masque de nuit", "Oreiller"], (await PublicListAsync("fr")).Select(i => i.Name));
        // Langue non prise en charge : le français
        Assert.Equal(["Masque de nuit", "Oreiller"], (await PublicListAsync("de")).Select(i => i.Name));
    }

    [Fact]
    public async Task Admin_relit_modifie_et_retire_les_traductions()
    {
        await admin.SaveAsync(Mask);
        var saved = Assert.Single(await admin.GetListAsync());
        Assert.Equal(("Masque de nuit", "Sleep mask", "Blocks the light.", null, null),
            (saved.Name, saved.NameEn, saved.DescriptionEn, saved.NameEs, saved.DescriptionEs));
        using (CultureScope.Use("en"))
            Assert.Equal(("Sleep mask", "en"), ((await admin.GetAsync(saved.Id))!.DisplayName, (await admin.GetAsync(saved.Id))!.DisplayLanguage));
        using (CultureScope.Use("es"))
            Assert.Equal(("Masque de nuit", "fr"), ((await admin.GetAsync(saved.Id))!.DisplayName, (await admin.GetAsync(saved.Id))!.DisplayLanguage));

        // Modification : l'anglais change, l'espagnol est ajouté (espaces retirés)
        Assert.Equal(EquipmentSaveStatus.Saved, (await admin.SaveAsync(Mask with
        {
            Id = saved.Id, NameEn = "  Eye mask ", NameEs = "Antifaz", DescriptionEs = "Bloquea la luz."
        })).Status);
        db.ChangeTracker.Clear();
        var updated = (await admin.GetAsync(saved.Id))!;
        Assert.Equal(("Eye mask", "Blocks the light.", "Antifaz", "Bloquea la luz."),
            (updated.NameEn, updated.DescriptionEn, updated.NameEs, updated.DescriptionEs));
        Assert.Equal(2, await db.EquipmentTranslations.CountAsync());

        // Champs absents (null, client à l'ancien format) : traductions inchangées
        Assert.Equal(EquipmentSaveStatus.Saved, (await admin.SaveAsync(Mask with
        {
            Id = saved.Id, NameEn = null, DescriptionEn = null, NameEs = null, DescriptionEs = null
        })).Status);
        db.ChangeTracker.Clear();
        Assert.Equal(2, await db.EquipmentTranslations.CountAsync());

        // Deux champs vides (ou blancs) : la traduction est retirée, le français reste
        Assert.Equal(EquipmentSaveStatus.Saved, (await admin.SaveAsync(Mask with
        {
            Id = saved.Id, NameEn = " ", DescriptionEn = null, NameEs = "Antifaz", DescriptionEs = "Bloquea la luz."
        })).Status);
        db.ChangeTracker.Clear();
        Assert.Equal("es", (await db.EquipmentTranslations.SingleAsync()).Language);
        Assert.Equal(["Masque de nuit"], (await PublicListAsync("en")).Select(i => i.Name));
    }

    [Theory]
    [InlineData("Sleep mask", null, null, null, "descriptionEn")]
    [InlineData(null, "Blocks the light.", null, null, "nameEn")]
    [InlineData(null, null, "Antifaz", "", "descriptionEs")]
    [InlineData(null, null, " ", "Bloquea la luz.", "nameEs")]
    public async Task Traduction_incomplete_refusee_sans_ecriture(string? nameEn, string? descriptionEn, string? nameEs, string? descriptionEs, string field)
    {
        var result = await admin.SaveAsync(Mask with { NameEn = nameEn, DescriptionEn = descriptionEn, NameEs = nameEs, DescriptionEs = descriptionEs });
        Assert.Equal(EquipmentSaveStatus.InvalidInput, result.Status);
        var error = Assert.Single(result.Errors);
        Assert.Equal(field, char.ToLowerInvariant(error.Field[0]) + error.Field[1..]);
        Assert.Equal("required", error.Code);
        Assert.Empty(await db.Equipment.ToListAsync());
        Assert.Empty(await db.EquipmentTranslations.ToListAsync());
    }

    [Fact]
    public async Task Nom_traduit_limite_a_200_caracteres()
    {
        Assert.Equal(EquipmentSaveStatus.Saved, (await admin.SaveAsync(Mask with { NameEn = new string('a', 200) })).Status);
        var result = await admin.SaveAsync(Pillow with { NameEs = new string('a', 201) });
        Assert.Equal(EquipmentSaveStatus.InvalidInput, result.Status);
        Assert.Equal(("NameEs", "invalid_length"), (Assert.Single(result.Errors).Field, result.Errors[0].Code));
        Assert.Single(await db.Equipment.ToListAsync());
    }

    [Fact]
    public async Task Recherche_admin_par_nom_dans_les_trois_langues()
    {
        await admin.SaveAsync(Mask);
        await admin.SaveAsync(Pillow);
        Assert.Equal(["Masque de nuit"], (await admin.GetListAsync(search: "sleep")).Select(p => p.Name));
        Assert.Equal(["Oreiller"], (await admin.GetListAsync(search: "ALMO")).Select(p => p.Name));
        Assert.Equal(["Oreiller"], (await admin.GetListAsync(search: "oreil")).Select(p => p.Name));
    }

    [Fact]
    public async Task Suppression_du_produit_retire_ses_traductions()
    {
        await admin.SaveAsync(Mask);
        var product = Assert.Single(await admin.GetListAsync());
        Assert.True(await admin.DeleteAsync(product.Id));
        Assert.Empty(await db.EquipmentTranslations.ToListAsync());
    }

    [Fact]
    public async Task Seed_demo_ajoute_les_traductions_manquantes_sans_ecraser_celles_de_l_admin()
    {
        await DemoEquipment.SeedAsync(db);
        Assert.Equal(16, await db.EquipmentTranslations.CountAsync());
        Assert.Contains("Cotton sleep mask", (await PublicListAsync("en")).Select(i => i.Name));

        // Produit déjà présent : l'anglais saisi par un admin reste, l'espagnol retiré revient
        var mask = await db.Equipment.Include(e => e.Translations).SingleAsync(e => e.AffiliateUrl.EndsWith("/masque-de-nuit"));
        mask.Translations.Single(t => t.Language == "en").Name = "Admin mask";
        mask.Translations.Remove(mask.Translations.Single(t => t.Language == "es"));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoEquipment.SeedAsync(db);
        db.ChangeTracker.Clear();
        Assert.Equal(8, await db.Equipment.CountAsync());
        Assert.Equal(16, await db.EquipmentTranslations.CountAsync());
        Assert.Contains("Admin mask", (await PublicListAsync("en")).Select(i => i.Name));
        Assert.Contains("Antifaz de algodón", (await PublicListAsync("es")).Select(i => i.Name));
    }

    [Fact]
    public async Task Seed_demo_ne_traduit_pas_un_produit_dont_le_francais_a_change()
    {
        await DemoEquipment.SeedAsync(db);
        var mask = await db.Equipment.Include(e => e.Translations).SingleAsync(e => e.AffiliateUrl.EndsWith("/masque-de-nuit"));
        mask.Name = "Masque en soie"; mask.Translations.Clear();
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await DemoEquipment.SeedAsync(db);
        Assert.False(await db.EquipmentTranslations.AnyAsync(t => t.EquipmentId == mask.Id));
    }

    // Un autre admin ajoute la même langue entre la lecture et l'écriture : pas d'erreur 500, la saisie est appliquée
    [Fact]
    public async Task Ajout_simultane_de_la_meme_langue_reapplique_la_saisie()
    {
        await admin.SaveAsync(Pillow);
        var id = (await db.Equipment.SingleAsync()).Id;
        var concurrent = new BeforeSaveOnce(connection, other =>
            other.EquipmentTranslations.Add(new() { EquipmentId = id, Language = "en", Name = "Autre admin", Description = "Autre" }));
        using var racing = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).AddInterceptors(concurrent).Options);

        var result = await new AdminEquipmentService(racing).SaveAsync(Pillow with { Id = id, NameEn = "Pillow", DescriptionEn = "Washable cover." });

        Assert.Equal(EquipmentSaveStatus.Saved, result.Status);
        Assert.True(concurrent.Done);
        db.ChangeTracker.Clear();
        var english = await db.EquipmentTranslations.SingleAsync(t => t.EquipmentId == id && t.Language == "en");
        Assert.Equal(("Pillow", "Washable cover."), (english.Name, english.Description));
    }

    // Un autre admin change la description anglaise pendant qu'on enregistre seulement un nouveau nom : la paire
    // soumise est écrite en entier (aucun mélange du nom de l'un et de la description de l'autre)
    [Fact]
    public async Task Enregistrements_simultanes_ne_melangent_pas_nom_et_description()
    {
        await admin.SaveAsync(Mask);
        var id = (await db.Equipment.SingleAsync()).Id;
        var concurrent = new BeforeSaveOnce(connection, other =>
            other.EquipmentTranslations.Single(t => t.EquipmentId == id && t.Language == "en").Description = "Autre admin");
        using var racing = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).AddInterceptors(concurrent).Options);

        Assert.Equal(EquipmentSaveStatus.Saved, (await new AdminEquipmentService(racing).SaveAsync(Mask with { Id = id, NameEn = "Eye mask" })).Status);

        Assert.True(concurrent.Done);
        db.ChangeTracker.Clear();
        var english = await db.EquipmentTranslations.SingleAsync(t => t.EquipmentId == id && t.Language == "en");
        Assert.Equal(("Eye mask", "Blocks the light."), (english.Name, english.Description));
    }

    // Un admin qui ne touche pas à la traduction (ici l'ordre d'affichage) n'écrase pas celle modifiée au même moment
    [Fact]
    public async Task Paire_inchangee_ne_reecrit_pas_la_traduction_d_un_autre_admin()
    {
        await admin.SaveAsync(Mask);
        var id = (await db.Equipment.SingleAsync()).Id;
        var concurrent = new BeforeSaveOnce(connection, other =>
        {
            var english = other.EquipmentTranslations.Single(t => t.EquipmentId == id && t.Language == "en");
            english.Name = "Eye mask"; english.Description = "Blocks light.";
        });
        using var racing = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).AddInterceptors(concurrent).Options);

        Assert.Equal(EquipmentSaveStatus.Saved, (await new AdminEquipmentService(racing).SaveAsync(Mask with { Id = id, DisplayOrder = 99 })).Status);

        Assert.True(concurrent.Done);
        db.ChangeTracker.Clear();
        var saved = await db.EquipmentTranslations.SingleAsync(t => t.EquipmentId == id && t.Language == "en");
        Assert.Equal(("Eye mask", "Blocks light."), (saved.Name, saved.Description));
        Assert.Equal(99, (await db.Equipment.SingleAsync()).DisplayOrder);
    }

    // Exécute une écriture concurrente (autre contexte, même base) juste avant le premier enregistrement
    private sealed class BeforeSaveOnce(SqliteConnection connection, Action<ApplicationDbContext> change) : SaveChangesInterceptor
    {
        public bool Done { get; private set; }
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Done)
            {
                Done = true;
                using var other = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
                change(other);
                await other.SaveChangesAsync(cancellationToken);
            }
            return result;
        }
    }
}
