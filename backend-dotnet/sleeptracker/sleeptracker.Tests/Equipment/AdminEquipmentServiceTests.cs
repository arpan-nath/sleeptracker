using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;
namespace sleeptracker.Tests.Equipment;

public sealed class AdminEquipmentServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminEquipmentService admin;
    private readonly EquipmentService equipment;
    private static SaveEquipmentCommand Product => new(null,"Masque", "Description factuelle", "https://example.com/image.jpg", "https://example.com/product", 1, 10);
    public AdminEquipmentServiceTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        admin = new(db); equipment = new(db, NullLogger<EquipmentService>.Instance);
    }
    public void Dispose() { db.Dispose(); connection.Dispose(); }

    [Fact]
    public async Task Creation_ordre_public_et_modification_preservent_compteur_et_drapeaux()
    {
        Assert.Equal(EquipmentSaveStatus.Saved,(await admin.SaveAsync(Product)).Status);
        var first=Assert.Single(await admin.GetListAsync());
        Assert.Equal(0,first.AffiliateClickCount);
        Assert.Equal(Product.AffiliateUrl,await equipment.RegisterAffiliateClickAsync(first.Id));
        db.ChangeTracker.Clear();
        var tracked=await db.Equipment.SingleAsync();tracked.IsFeatured=true;tracked.IsSponsored=true;
        await db.SaveChangesAsync();
        Assert.Equal(EquipmentSaveStatus.Saved,(await admin.SaveAsync(Product with {Id=first.Id,Name="Z",DisplayOrder=20})).Status);
        await admin.SaveAsync(Product with {Name="A",DisplayOrder=-1});
        var list=await equipment.GetListAsync(null);
        Assert.Equal(new[]{"A","Z"},list.Items.Select(e=>e.Name));
        db.ChangeTracker.Clear();var saved=await db.Equipment.SingleAsync(e=>e.Id==first.Id);
        Assert.Equal(1,saved.AffiliateClickCount); Assert.True(saved.IsFeatured); Assert.True(saved.IsSponsored);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,test")]
    [InlineData("/relative")]
    [InlineData("https://user:pass@example.com")]
    public async Task Url_invalide_refusee_sans_ecriture(string url)
    {
        var result=await admin.SaveAsync(Product with {AffiliateUrl=url});
        Assert.Equal(EquipmentSaveStatus.InvalidInput,result.Status);
        Assert.Contains(result.Errors,e=>e.Field=="AffiliateUrl");
        Assert.Empty(await admin.GetListAsync());
    }
    [Fact]
    public async Task Validation_image_categorie_et_champs_requis()
    {
        var result=await admin.SaveAsync(Product with {Name=" ",Description=" ",ImageUrl="ftp://example.com",CategoryId=999});
        Assert.Equal(EquipmentSaveStatus.InvalidInput,result.Status);
        Assert.Equal(4,result.Errors.Count);
        Assert.Equal(EquipmentSaveStatus.InvalidInput,(await admin.SaveAsync(Product with {Name=new string('x',201)})).Status);
    }
    [Fact]
    public async Task Clics_repetes_atomiques_meme_avec_entite_deja_chargee()
    {
        await admin.SaveAsync(Product);var e=await db.Equipment.SingleAsync();
        for(var i=0;i<25;i++) Assert.Equal(Product.AffiliateUrl,await equipment.RegisterAffiliateClickAsync(e.Id));
        // Le contexte garde une valeur périmée mais SaveChanges ne réécrit pas une propriété non modifiée.
        await admin.SaveAsync(Product with {Id=e.Id,Name="Modifié"});
        Assert.Equal(25,(await admin.GetAsync(e.Id))!.AffiliateClickCount);
    }
    [Fact]
    public async Task Produit_absent_et_ancien_lien_invalide_ne_sont_pas_comptes()
    {
        Assert.Null(await equipment.RegisterAffiliateClickAsync(999));
        db.Equipment.Add(new Models.Equipment {Name="Ancien", Description="Test",CategoryId=1,AffiliateUrl="javascript:alert(1)"});
        await db.SaveChangesAsync();var e=await db.Equipment.SingleAsync();
        Assert.Null(await equipment.RegisterAffiliateClickAsync(e.Id));
        Assert.Equal(0,(await admin.GetAsync(e.Id))!.AffiliateClickCount);
    }
    [Fact]
    public async Task Suppression_conserve_categorie_et_refuse_identifiant_inconnu()
    {
        await admin.SaveAsync(Product);var e=Assert.Single(await admin.GetListAsync());
        Assert.True(await admin.DeleteAsync(e.Id));Assert.Null(await admin.GetAsync(e.Id));
        Assert.Contains(await admin.GetCategoriesAsync(),c=>c.Id==1);
        Assert.False(await admin.DeleteAsync(e.Id));
        Assert.Equal(EquipmentSaveStatus.NotFound,(await admin.SaveAsync(Product with {Id=e.Id})).Status);
    }
}
