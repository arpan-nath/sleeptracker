using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data.Seed;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;
public sealed class AdminArticlesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/articles";
    private static object Draft(string title, string? slug = null) => new { title, slug, typeId = 1, summary = "Résumé", body = "Contenu sans HTML", tagsText = "repos" };
    private static async Task<JsonElement> Json(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Theory]
    [InlineData("User")]
    [InlineData("Redacteur")]
    [InlineData("AdminUtilisateur")]
    [InlineData("AdminMateriel")]
    public async Task Refuse_les_roles_hors_section(string role)
    {
        var account = await TestAccounts.CreateAsync(factory, role);
        using var client = factory.ClientFor(account.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Url, Draft("Interdit"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync(Url + "/1")).StatusCode);
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("AdminArticle")]
    public async Task Cycle_administratif_et_validation(string role)
    {
        var account = await TestAccounts.CreateAsync(factory, role);
        using var client = factory.ClientFor(account.Id);
        var title = "Article " + Guid.NewGuid().ToString("N");
        var invalid = await client.PostAsJsonAsync(Url, new { });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.True((await Json(invalid)).GetProperty("errors").TryGetProperty("title", out _));
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(Url, Draft(title))).StatusCode);
        var list = await Json(await client.GetAsync(Url + "?search=" + Uri.EscapeDataString(title) + "&state=Draft"));
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var item = list.GetProperty("items")[0];
        var id = item.GetProperty("id").GetInt32();
        var slug = item.GetProperty("slug").GetString();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Url, Draft(title, slug))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Url}/{id}", Draft(title + " modifié"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"{Url}/{id}/publish", null)).StatusCode);
        Assert.Equal(2, (await Json(await client.GetAsync($"{Url}/{id}"))).GetProperty("article").GetProperty("status").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"{Url}/{id}/unpublish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Url}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Article_de_demo_enregistre_sans_changer_sa_couverture_locale()
    {
        // Base neuve : le seed des articles ne crée rien si un autre test en a déjà ajouté.
        using var isolated = new ApiFactory();
        var account = await TestAccounts.CreateAsync(isolated, "AdminArticle");
        using (var db = isolated.NewDb()) await DemoArticles.SeedAsync(db, account.Id);
        using var client = isolated.ClientFor(account.Id);
        int id;
        using (var db = isolated.NewDb()) id = (await db.Articles.SingleAsync(a => a.Slug == "routine-du-soir")).Id;
        var article = (await Json(await client.GetAsync($"{Url}/{id}"))).GetProperty("article");
        var cover = article.GetProperty("coverImageUrl").GetString();
        Assert.StartsWith("/img/demo/articles/", cover);

        var saved = await client.PutAsJsonAsync($"{Url}/{id}", new
        {
            title = article.GetProperty("title").GetString(), slug = article.GetProperty("slug").GetString(),
            typeId = article.GetProperty("typeId").GetInt32(), summary = article.GetProperty("summary").GetString(),
            body = article.GetProperty("body").GetString(), coverImageUrl = cover, tagsText = "routine"
        });

        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        using (var db = isolated.NewDb()) Assert.Equal(cover, (await db.Articles.SingleAsync(a => a.Id == id)).CoverImageUrl);
    }

    [Fact]
    public async Task Relecture_utilise_le_jeton_et_interdit_la_publication_directe()
    {
        var author = await TestAccounts.CreateAsync(factory, "User", "Redacteur", "AdminArticle");
        var reviewer = await TestAccounts.CreateAsync(factory, "AdminArticle");
        using var writer = factory.ClientFor(author.Id);
        using var admin = factory.ClientFor(reviewer.Id);
        var title = "Soumission " + Guid.NewGuid().ToString("N");
        await writer.PostAsJsonAsync("/api/writer/articles", Draft(title));
        using var db = factory.NewDb();
        var id = await db.Articles.Where(a => a.Title == title).Select(a => a.Id).SingleAsync();
        await writer.PostAsync($"/api/writer/articles/{id}/submit", null);
        var detail = await Json(await admin.GetAsync($"{Url}/{id}"));
        Assert.True(detail.GetProperty("canReview").GetBoolean());
        Assert.False((await Json(await writer.GetAsync($"{Url}/{id}"))).GetProperty("canReview").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Url}/{id}/publish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"{Url}/{id}", Draft("Modification interdite"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"{Url}/{id}/review", new { accepted = true, submissionToken = "perime" })).StatusCode);
        var token = detail.GetProperty("article").GetProperty("submissionToken").GetString();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PostAsJsonAsync($"{Url}/{id}/review", new { accepted = false, submissionToken = token })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"{Url}/{id}/review", new { accepted = true, submissionToken = token })).StatusCode);
    }
}
