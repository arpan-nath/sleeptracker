// ArticlesApiTests : /api/articles pour le client React (issue #86) — mêmes articles que /Articles,
// types traduits dans la langue de la requête, 404 pour un article absent ou non publié, jeton obligatoire.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Tests.Api;

public sealed class ArticlesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task SeedAsync()
    {
        await using var db = factory.NewDb();
        if (db.Articles.Any(a => a.Slug == "api-conseil")) return;
        var tag = new Tag { Name = "api-sommeil" };
        var conseil = new Article
        {
            AuthorUserId = ApiFactory.UserA, Slug = "api-conseil", Title = "Conseil API", TypeId = 1,
            Summary = "Résumé conseil.", Body = "## Routine\n- Se coucher à heure fixe\n\nUn paragraphe.",
            Status = ArticleStatus.Published, PublishedAt = DateTime.UtcNow.AddDays(-2)
        };
        conseil.ArticleTags.Add(new ArticleTag { Tag = tag });
        var science = new Article
        {
            AuthorUserId = ApiFactory.UserA, Slug = "api-science", Title = "Science API", TypeId = 3,
            Summary = "Résumé science.", Body = "Contenu science.",
            Status = ArticleStatus.Published, PublishedAt = DateTime.UtcNow.AddDays(-1)
        };
        var brouillon = new Article
        {
            AuthorUserId = ApiFactory.UserA, Slug = "api-brouillon", Title = "Brouillon API", TypeId = 1,
            Summary = "s", Body = "b", Status = ArticleStatus.Draft
        };
        db.Articles.AddRange(conseil, science, brouillon);
        await db.SaveChangesAsync();
    }

    private async Task<JsonElement> GetJsonAsync(string path, string culture = "fr")
    {
        using var api = factory.ClientFor(ApiFactory.UserA, culture);
        using var response = await api.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    private static string[] Slugs(JsonElement list) =>
        list.GetProperty("articles").EnumerateArray().Select(a => a.GetProperty("slug").GetString()!).ToArray();

    [Fact]
    public async Task Liste_les_articles_publies_sans_les_brouillons()
    {
        await SeedAsync();
        var slugs = Slugs(await GetJsonAsync("/api/articles"));
        Assert.Contains("api-conseil", slugs);
        Assert.Contains("api-science", slugs);
        Assert.DoesNotContain("api-brouillon", slugs);
    }

    [Fact]
    public async Task Filtre_par_type_et_par_tag()
    {
        await SeedAsync();
        var parType = await GetJsonAsync("/api/articles?type=3");
        Assert.Equal(3, parType.GetProperty("typeId").GetInt32());
        Assert.All(parType.GetProperty("articles").EnumerateArray(), a => Assert.Equal(3, a.GetProperty("type").GetProperty("id").GetInt32()));
        Assert.Contains("api-science", Slugs(parType));

        await using var db = factory.NewDb();
        var tagId = db.Tags.Single(t => t.Name == "api-sommeil").Id;
        var parTag = await GetJsonAsync($"/api/articles?tag={tagId}");
        Assert.Equal(["api-conseil"], Slugs(parTag));
    }

    [Fact]
    public async Task Type_traduit_dans_la_langue_de_la_requete()
    {
        await SeedAsync();
        var en = await GetJsonAsync("/api/articles", "en");
        Assert.Contains(en.GetProperty("types").EnumerateArray(), t => t.GetProperty("name").GetString() == "Advice");
        var detail = await GetJsonAsync("/api/articles/api-conseil", "es");
        Assert.Equal("Consejo", detail.GetProperty("type").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Detail_avec_corps_en_blocs_et_tags()
    {
        await SeedAsync();
        var article = await GetJsonAsync("/api/articles/api-conseil");
        Assert.Equal("Conseil API", article.GetProperty("title").GetString());
        var blocks = article.GetProperty("body").EnumerateArray().Select(b => b.GetProperty("kind").GetInt32()).ToArray();
        Assert.Equal([(int)DTOs.Articles.ArticleBlockKind.Heading, (int)DTOs.Articles.ArticleBlockKind.List, (int)DTOs.Articles.ArticleBlockKind.Paragraph], blocks);
        Assert.Equal("api-sommeil", article.GetProperty("tags")[0].GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("api-inconnu")]
    [InlineData("api-brouillon")]
    public async Task Article_absent_ou_non_publie_404(string slug)
    {
        await SeedAsync();
        using var api = factory.ClientFor(ApiFactory.UserA);
        using var response = await api.GetAsync($"/api/articles/{slug}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Cet article n’existe pas.", problem.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Lectures_publiques_sans_jeton_conservent_la_confidentialite_des_brouillons()
    {
        using var api = factory.ClientFor(null);
        await SeedAsync();
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/articles")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/articles/api-conseil")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync("/api/articles/api-brouillon")).StatusCode);
    }

    [Fact]
    public async Task Actions_jaime_et_commentaires_exigent_un_jeton()
    {
        await SeedAsync();
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/articles/api-conseil/like", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/articles/api-conseil/comments", new { content = "Bonjour" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync("/api/articles/api-conseil/comments/1")).StatusCode);
    }

    [Fact]
    public async Task Jaime_article_bascule_et_remonte_dans_la_liste_et_le_detail()
    {
        await SeedAsync();
        using var userA = factory.ClientFor(ApiFactory.UserA);
        using var likeRes = await userA.PostAsync("/api/articles/api-science/like", null);
        Assert.Equal(HttpStatusCode.OK, likeRes.StatusCode);
        using var likeJson = JsonDocument.Parse(await likeRes.Content.ReadAsStringAsync());
        Assert.True(likeJson.RootElement.GetProperty("liked").GetBoolean());
        Assert.Equal(1, likeJson.RootElement.GetProperty("likeCount").GetInt32());

        var detail = await GetJsonAsync("/api/articles/api-science");
        Assert.True(detail.GetProperty("likedByCurrentUser").GetBoolean());
        Assert.Equal(1, detail.GetProperty("likeCount").GetInt32());

        using var unlikeRes = await userA.PostAsync("/api/articles/api-science/like", null);
        Assert.Equal(HttpStatusCode.OK, unlikeRes.StatusCode);
        using var unlikeJson = JsonDocument.Parse(await unlikeRes.Content.ReadAsStringAsync());
        Assert.False(unlikeJson.RootElement.GetProperty("liked").GetBoolean());
        Assert.Equal(0, unlikeJson.RootElement.GetProperty("likeCount").GetInt32());

        Assert.Equal(HttpStatusCode.NotFound, (await userA.PostAsync("/api/articles/api-brouillon/like", null)).StatusCode);
    }

    [Fact]
    public async Task Commentaires_article_ajout_validation_et_suppression_restreinte_a_l_auteur()
    {
        await SeedAsync();
        using var userA = factory.ClientFor(ApiFactory.UserA);
        using var userB = factory.ClientFor(ApiFactory.UserB);

        // Validation 422 sur contenu vide
        using var emptyRes = await userA.PostAsJsonAsync("/api/articles/api-conseil/comments", new { content = "   " });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, emptyRes.StatusCode);

        // Création 201
        using var createdRes = await userA.PostAsJsonAsync("/api/articles/api-conseil/comments", new { content = "Excellent conseil !" });
        Assert.Equal(HttpStatusCode.Created, createdRes.StatusCode);
        using var createdDoc = JsonDocument.Parse(await createdRes.Content.ReadAsStringAsync());
        var commentId = createdDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("Excellent conseil !", createdDoc.RootElement.GetProperty("content").GetString());
        Assert.True(createdDoc.RootElement.GetProperty("canDelete").GetBoolean());

        // User B ne peut pas supprimer le commentaire de User A (403)
        Assert.Equal(HttpStatusCode.Forbidden, (await userB.DeleteAsync($"/api/articles/api-conseil/comments/{commentId}")).StatusCode);

        // User A peut supprimer son propre commentaire (204)
        Assert.Equal(HttpStatusCode.NoContent, (await userA.DeleteAsync($"/api/articles/api-conseil/comments/{commentId}")).StatusCode);
    }
}
