using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;
public sealed class AdminEquipmentApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/equipment";
    private static object Input(string name, int categoryId, string affiliateUrl = "https://example.com/product") => new {
        name, description = "Description factuelle", categoryId, displayOrder = -1, affiliateUrl,
        imageUrl = "https://example.com/image.jpg", affiliateClickCount = 999, isFeatured = false, isSponsored = false
    };
    private static async Task<JsonElement> Json(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    [Theory]
    [InlineData("User")]
    [InlineData("AdminArticle")]
    [InlineData("AdminUtilisateur")]
    public async Task Refuse_les_roles_hors_section(string role)
    {
        var user = await TestAccounts.CreateAsync(factory, role);
        using var client = factory.ClientFor(user.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Url, Input("Interdit", 1))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync(Url + "/1")).StatusCode);
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
    }
    [Theory]
    [InlineData("AdminMateriel")]
    [InlineData("SuperAdmin")]
    public async Task Cycle_CRUD_preserve_compteur_et_indicateurs(string role)
    {
        var user = await TestAccounts.CreateAsync(factory, role);
        using var client = factory.ClientFor(user.Id);
        var categories = await Json(await client.GetAsync(Url + "/categories"));
        var category = categories[0].GetProperty("id").GetInt32();
        var name = "Produit " + Guid.NewGuid().ToString("N");
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(Url, Input(name, category))).StatusCode);
        var list = await Json(await client.GetAsync(Url + "?search=" + Uri.EscapeDataString(name) + "&categoryId=" + category));
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var id = list.GetProperty("items")[0].GetProperty("id").GetInt32();
        using (var db = factory.NewDb()) {
            var stored = await db.Equipment.SingleAsync(e => e.Id == id);
            Assert.Equal(0, stored.AffiliateClickCount);
            stored.AffiliateClickCount = 7; stored.IsFeatured = true; stored.IsSponsored = true;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Url}/{id}", Input(name + " modifié", category))).StatusCode);
        using (var db = factory.NewDb()) {
            var stored = await db.Equipment.SingleAsync(e => e.Id == id);
            Assert.Equal(7, stored.AffiliateClickCount); Assert.True(stored.IsFeatured); Assert.True(stored.IsSponsored);
        }
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Url}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{id}")).StatusCode);
    }
    [Fact]
    public async Task Validation_personnalisee_et_URL_dangereuses_refusees()
    {
        var user = await TestAccounts.CreateAsync(factory, "AdminMateriel");
        using var client = factory.ClientFor(user.Id);
        var empty = await client.PostAsJsonAsync(Url, new { });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        var errors = (await Json(empty)).GetProperty("errors");
        foreach (var field in new[] { "name", "description", "affiliateUrl", "categoryId", "displayOrder" }) Assert.True(errors.TryGetProperty(field, out _));
        var invalid = await client.PostAsJsonAsync(Url, Input("Produit", -1, "javascript:alert(1)"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        errors = (await Json(invalid)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("affiliateUrl", out _)); Assert.True(errors.TryGetProperty("categoryId", out _));
    }
}
