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
    [Theory]
    [InlineData("/img/demo/materiel/masque-de-nuit.webp")]
    [InlineData("/img/produit.png")]
    [InlineData("/img/a/b/c/Photo_2.v1.JPG")]
    [InlineData("  /img/demo/materiel/masque-de-nuit.webp  ")]
    [InlineData("https://example.com/image.jpg?taille=2#haut")]
    [InlineData("http://example.com/image.jpg")]
    [InlineData("HTTPS://example.com/image.jpg")]
    public async Task Image_locale_sous_img_ou_externe_http_acceptee(string url)
    {
        var result=await admin.SaveAsync(Product with {ImageUrl=url});
        Assert.Equal(EquipmentSaveStatus.Saved,result.Status);
        Assert.Equal(url.Trim(),Assert.Single(await admin.GetListAsync()).ImageUrl);
    }

    [Theory]
    [InlineData("/img")]
    [InlineData("/img/")]
    [InlineData("/img/demo/")]
    [InlineData("img/photo.webp")]
    [InlineData("~/img/photo.webp")]
    [InlineData("./img/photo.webp")]
    [InlineData("/IMG/photo.webp")]
    [InlineData("/images/photo.webp")]
    [InlineData("/imgs/photo.webp")]
    [InlineData("/css/site.css")]
    [InlineData("//example.com/img/photo.webp")]
    [InlineData("//img/photo.webp")]
    [InlineData("/img//photo.webp")]
    [InlineData("/\\example.com/photo.webp")]
    [InlineData("/img\\photo.webp")]
    [InlineData("/img/..\\appsettings.json")]
    [InlineData("\\img\\photo.webp")]
    [InlineData("/img/../appsettings.json")]
    [InlineData("/img/demo/../../appsettings.json")]
    [InlineData("/img/..")]
    [InlineData("/img/./photo.webp")]
    [InlineData("/img/.cache")]
    [InlineData("/img/photo..webp")]
    [InlineData("/img/%2e%2e/appsettings.json")]
    [InlineData("/img/%2E%2E%2Fappsettings.json")]
    [InlineData("/img/.%2e/appsettings.json")]
    [InlineData("/img/%252e%252e/appsettings.json")]
    [InlineData("/img/%5c..%5cappsettings.json")]
    [InlineData("%2Fimg%2Fphoto.webp")]
    [InlineData("/img/photo.webp?x=/../..")]
    [InlineData("/img/photo.webp#fragment")]
    [InlineData("/img/mon image.webp")]
    [InlineData("/img/photo\n.webp")]
    [InlineData("/img/\t../appsettings.json")]
    [InlineData("javascript:alert(1)")]
    [InlineData("javascript:/img/photo.webp")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("file:///img/photo.webp")]
    [InlineData("ftp://example.com/img/photo.webp")]
    [InlineData("https://user:pass@example.com/photo.webp")]
    public async Task Image_dangereuse_ou_hors_img_refusee_sans_ecriture(string url)
    {
        var result=await admin.SaveAsync(Product with {ImageUrl=url});
        Assert.Equal(EquipmentSaveStatus.InvalidInput,result.Status);
        Assert.Equal("ImageUrl",Assert.Single(result.Errors).Field);
        Assert.Empty(await admin.GetListAsync());
    }

    [Fact]
    public async Task Image_locale_limitee_a_1000_caracteres()
    {
        var longest="/img/"+new string('a',995);
        Assert.Equal(EquipmentSaveStatus.Saved,(await admin.SaveAsync(Product with {ImageUrl=longest})).Status);
        Assert.Equal(EquipmentSaveStatus.InvalidInput,(await admin.SaveAsync(Product with {ImageUrl=longest+"a"})).Status);
    }

    [Fact]
    public async Task Lien_marchand_reste_http_seulement()
    {
        var result=await admin.SaveAsync(Product with {AffiliateUrl="/img/demo/materiel/masque-de-nuit.webp"});
        Assert.Equal("AffiliateUrl",Assert.Single(result.Errors).Field);
        Assert.Empty(await admin.GetListAsync());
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
