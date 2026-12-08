// EquipmentHttpTests : matériel public (issue #86). /Equipment renvoie vers l'écran React en gardant ses filtres
// (y compris l'ancien ?categoryId=X) ; /api/equipment, public, filtre par plusieurs catégories et traduit leurs noms.
// La barre de filtres elle-même est rendue par le client React (src/equipment/Equipment.tsx).
using System.Net;
using System.Text.Json;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Equipment;

public sealed class EquipmentHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ReactEquipment = "http://localhost:5173/app/equipment";

    private async Task SeedEquipmentAsync()
    {
        await using var db = factory.NewDb();
        if (db.Equipment.Any(e => e.Name == "Masque-Http-Cat1")) return;

        db.Equipment.AddRange(
            new Models.Equipment
            {
                Name = "Masque-Http-Cat1",
                CategoryId = 1,
                DisplayOrder = 10,
                Description = "Accessoire de test",
                AffiliateUrl = "https://www.example.com/cat1"
            },
            new Models.Equipment
            {
                Name = "Oreiller-Http-Cat2",
                CategoryId = 2,
                DisplayOrder = 20,
                Description = "Literie de test",
                AffiliateUrl = "https://www.example.com/cat2"
            },
            new Models.Equipment
            {
                Name = "Diffuseur-Http-Cat3",
                CategoryId = 3,
                DisplayOrder = 30,
                Description = "Aromathérapie de test",
                AffiliateUrl = "https://www.example.com/cat3"
            });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Lien_marchand_API_compte_le_clic_sans_passer_par_MVC()
    {
        await SeedEquipmentAsync();
        int id; long before;
        await using (var db = factory.NewDb())
        {
            var item = db.Equipment.Single(e => e.Name == "Masque-Http-Cat1");
            id = item.Id; before = item.AffiliateClickCount;
        }
        using var client = factory.ClientFor(null);
        var response = await client.GetAsync($"/api/equipment/{id}/merchant");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("https://www.example.com/cat1", response.Headers.Location!.ToString());
        Assert.True(response.Headers.CacheControl!.NoStore);
        await using var check = factory.NewDb();
        Assert.Equal(before + 1, check.Equipment.Single(e => e.Id == id).AffiliateClickCount);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/equipment/2147483647/merchant")).StatusCode);
    }

    private async Task<JsonElement> ListAsync(string query, string culture = "fr")
    {
        using var client = factory.ClientFor(null, culture);
        using var response = await client.GetAsync("/api/equipment" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    private static string[] Names(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToArray();

    // Le catalogue MVC et ses filtres sont vérifiés dans RazorEquipmentHttpTests.

    [Fact]
    public async Task Filtre_multi_categories_renvoie_les_produits_des_categories_cochees()
    {
        await SeedEquipmentAsync();
        var list = await ListAsync("?categoryIds=1&categoryIds=2");

        var names = Names(list);
        Assert.Contains("Masque-Http-Cat1", names);
        Assert.Contains("Oreiller-Http-Cat2", names);
        Assert.DoesNotContain("Diffuseur-Http-Cat3", names);
        Assert.Equal([1, 2], list.GetProperty("selectedCategoryIds").EnumerateArray().Select(i => i.GetInt32()).Order());
    }

    [Fact]
    public async Task Retrocompatibilite_parametre_unique_categoryId_et_fusion_avec_categoryIds()
    {
        await SeedEquipmentAsync();

        var single = Names(await ListAsync("?categoryId=2"));
        Assert.DoesNotContain("Masque-Http-Cat1", single);
        Assert.Contains("Oreiller-Http-Cat2", single);
        Assert.DoesNotContain("Diffuseur-Http-Cat3", single);

        var merged = Names(await ListAsync("?categoryId=1&categoryIds=3"));
        Assert.Contains("Masque-Http-Cat1", merged);
        Assert.DoesNotContain("Oreiller-Http-Cat2", merged);
        Assert.Contains("Diffuseur-Http-Cat3", merged);
    }

    [Fact]
    public async Task Catalogue_public_sans_lien_marchand_et_categories_traduites()
    {
        await SeedEquipmentAsync();
        var list = await ListAsync("?lang=en");

        // Le lien marchand passe par /Equipment/{id}/merchant (clic compté) : jamais exposé par l'API
        Assert.DoesNotContain("example.com", list.GetRawText());
        var french = await ListAsync("?lang=fr");
        var englishCategories = list.GetProperty("categories").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToArray();
        var frenchCategories = french.GetProperty("categories").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToArray();
        Assert.Equal(frenchCategories.Length, englishCategories.Length);
        Assert.NotEqual(frenchCategories, englishCategories);
    }

    [Fact]
    public async Task Jaime_materiel_exige_un_jeton_bascule_et_remonte_dans_la_liste()
    {
        await SeedEquipmentAsync();
        int id;
        await using (var db = factory.NewDb())
            id = db.Equipment.Single(e => e.Name == "Masque-Http-Cat1").Id;

        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/equipment/{id}/like", null)).StatusCode);

        using var userA = factory.ClientFor(ApiFactory.UserA);
        using var likeRes = await userA.PostAsync($"/api/equipment/{id}/like", null);
        Assert.Equal(HttpStatusCode.OK, likeRes.StatusCode);
        using var likeDoc = JsonDocument.Parse(await likeRes.Content.ReadAsStringAsync());
        Assert.True(likeDoc.RootElement.GetProperty("liked").GetBoolean());
        Assert.Equal(1, likeDoc.RootElement.GetProperty("likeCount").GetInt32());

        using var listRes = await userA.GetAsync("/api/equipment");
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
        using var listDoc = JsonDocument.Parse(await listRes.Content.ReadAsStringAsync());
        var item = listDoc.RootElement.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetInt32() == id);
        Assert.True(item.GetProperty("likedByCurrentUser").GetBoolean());
        Assert.Equal(1, item.GetProperty("likeCount").GetInt32());

        using var unlikeRes = await userA.PostAsync($"/api/equipment/{id}/like", null);
        Assert.Equal(HttpStatusCode.OK, unlikeRes.StatusCode);
        using var unlikeDoc = JsonDocument.Parse(await unlikeRes.Content.ReadAsStringAsync());
        Assert.False(unlikeDoc.RootElement.GetProperty("liked").GetBoolean());
        Assert.Equal(0, unlikeDoc.RootElement.GetProperty("likeCount").GetInt32());

        Assert.Equal(HttpStatusCode.NotFound, (await userA.PostAsync("/api/equipment/2147483647/like", null)).StatusCode);
    }
}
