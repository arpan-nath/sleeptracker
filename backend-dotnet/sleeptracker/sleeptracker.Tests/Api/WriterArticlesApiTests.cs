// « Mes articles » de l'écran React (issue #86) : mêmes restrictions que WriterArticlesController — rôle Redacteur,
// articles de l'auteur seulement, édition des brouillons et des refus seulement, soumission à la relecture.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

public sealed class WriterArticlesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static object Draft(string title) => new
    {
        title, slug = (string?)null, typeId = 1, summary = "Résumé de l'article.",
        body = "## Routine\n- Se coucher à heure fixe\n\nUn paragraphe.", coverImageUrl = (string?)null, tagsText = "routine, repos"
    };

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    private async Task<JsonElement> MineAsync(HttpClient api) => await JsonAsync(await api.GetAsync("/api/writer/articles"));

    private static JsonElement ByTitle(JsonElement list, string title) =>
        list.EnumerateArray().Single(a => a.GetProperty("title").GetString() == title);

    [Fact]
    public async Task Reserve_aux_redacteurs()
    {
        var member = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(member.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync("/api/writer/articles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync("/api/writer/articles", Draft("Interdit"))).StatusCode);
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/writer/articles")).StatusCode);
    }

    [Theory]
    [InlineData("fr", "chemin local")]
    [InlineData("en", "local path")]
    [InlineData("es", "ruta local")]
    public async Task Couverture_locale_acceptee_et_chemin_dangereux_refuse_en_422(string culture, string message)
    {
        var writer = await TestAccounts.CreateAsync(factory, "User", "Redacteur");
        using var api = factory.ClientFor(writer.Id, culture);
        var title = $"Couverture {Guid.NewGuid():N}";
        object Input(string cover) => new { title, typeId = 1, summary = "Résumé.", body = "Texte.", coverImageUrl = cover };

        var refused = await api.PostAsJsonAsync("/api/writer/articles", Input("/img/%2e%2e/appsettings.json"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Contains(message, (await JsonAsync(refused)).GetProperty("errors").GetProperty("coverImageUrl")[0].GetString());

        const string local = "/img/demo/articles/routine-du-soir.webp";
        Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsJsonAsync("/api/writer/articles", Input(local))).StatusCode);
        var id = ByTitle(await MineAsync(api), title).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await api.PutAsJsonAsync($"/api/writer/articles/{id}", Input(local))).StatusCode);
    }

    [Fact]
    public async Task Champs_obligatoires_et_HTML_refuses_en_422()
    {
        var writer = await TestAccounts.CreateAsync(factory, "User", "Redacteur");
        using var api = factory.ClientFor(writer.Id);

        var empty = await api.PostAsJsonAsync("/api/writer/articles", new { });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        var errors = (await JsonAsync(empty)).GetProperty("errors");
        Assert.Equal("Saisissez le titre de l’article.", errors.GetProperty("title")[0].GetString());
        foreach (var field in new[] { "typeId", "summary", "body" }) Assert.True(errors.TryGetProperty(field, out _), field);

        var html = await api.PostAsJsonAsync("/api/writer/articles", new
        {
            title = "Avec HTML", typeId = 1, summary = "Résumé.", body = "<script>alert(1)</script>"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, html.StatusCode);
        Assert.True((await JsonAsync(html)).GetProperty("errors").TryGetProperty("body", out _));
        Assert.Equal(0, (await MineAsync(api)).GetArrayLength());
    }

    [Fact]
    public async Task Creer_modifier_puis_soumettre_ensuite_plus_modifiable()
    {
        var writer = await TestAccounts.CreateAsync(factory, "User", "Redacteur");
        using var api = factory.ClientFor(writer.Id);
        var title = $"Brouillon {Guid.NewGuid():N}";

        Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsJsonAsync("/api/writer/articles", Draft(title))).StatusCode);
        var draft = ByTitle(await MineAsync(api), title);
        Assert.Equal((int)ArticleStatus.Draft, draft.GetProperty("status").GetInt32());
        Assert.True(draft.GetProperty("editable").GetBoolean());
        Assert.Equal(["repos", "routine"], draft.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).Order());
        var id = draft.GetProperty("id").GetInt32();

        var updated = await api.PutAsJsonAsync($"/api/writer/articles/{id}", Draft(title + " modifié"));
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal(title + " modifié", (await JsonAsync(await api.GetAsync($"/api/writer/articles/{id}"))).GetProperty("title").GetString());

        var submitted = await api.PostAsync($"/api/writer/articles/{id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var article = await JsonAsync(submitted);
        Assert.Equal((int)ArticleStatus.Submitted, article.GetProperty("status").GetInt32());
        Assert.False(article.GetProperty("editable").GetBoolean());

        // Soumis : l'auteur ne peut plus le modifier ni le soumettre de nouveau
        Assert.NotEqual(HttpStatusCode.NoContent, (await api.PutAsJsonAsync($"/api/writer/articles/{id}", Draft("Après soumission"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsync($"/api/writer/articles/{id}/submit", null)).StatusCode);
        Assert.Equal(title + " modifié", (await JsonAsync(await api.GetAsync($"/api/writer/articles/{id}"))).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Un_redacteur_ne_voit_ni_ne_modifie_l_article_d_un_autre()
    {
        var author = await TestAccounts.CreateAsync(factory, "User", "Redacteur");
        var other = await TestAccounts.CreateAsync(factory, "User", "Redacteur");
        using var authorApi = factory.ClientFor(author.Id);
        var title = $"Privé {Guid.NewGuid():N}";
        await authorApi.PostAsJsonAsync("/api/writer/articles", Draft(title));
        var id = ByTitle(await MineAsync(authorApi), title).GetProperty("id").GetInt32();

        using var otherApi = factory.ClientFor(other.Id);
        Assert.Equal(0, (await MineAsync(otherApi)).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await otherApi.GetAsync($"/api/writer/articles/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherApi.PutAsJsonAsync($"/api/writer/articles/{id}", Draft("Piraté"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherApi.PostAsync($"/api/writer/articles/{id}/submit", null)).StatusCode);
    }

    [Fact]
    public async Task Un_refus_montre_son_motif_et_redevient_modifiable()
    {
        var writer = await TestAccounts.CreateAsync(factory, "User", "Redacteur");
        await using (var db = factory.NewDb())
        {
            db.Articles.Add(new Article
            {
                AuthorUserId = writer.Id, Title = "Refusé", Slug = $"refuse-{Guid.NewGuid():N}", TypeId = 1, Summary = "Résumé.",
                Body = "Contenu.", Status = ArticleStatus.Rejected, RejectionReason = "Sources à préciser", RequiresReview = true
            });
            await db.SaveChangesAsync();
        }
        using var api = factory.ClientFor(writer.Id);
        var rejected = ByTitle(await MineAsync(api), "Refusé");
        Assert.Equal("Sources à préciser", rejected.GetProperty("rejectionReason").GetString());
        Assert.True(rejected.GetProperty("editable").GetBoolean());
        Assert.Equal("Conseil", rejected.GetProperty("typeName").GetString());
    }
}
