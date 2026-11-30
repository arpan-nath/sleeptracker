// ArticlesHttpTests : page publique /Articles — filtres accessibles (.visually-hidden),
// auto-application progressive (data-st-auto-filter, bouton Appliquer dans <noscript>) et réinitialisation.
using System.Net;
using System.Text.RegularExpressions;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Articles;

public sealed class ArticlesHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task SeedPublishedArticlesAsync()
    {
        await using var db = factory.NewDb();
        if (db.Articles.Any(a => a.Slug == "http-conseil")) return;

        var tag = new Tag { Name = "sommeil-http" };
        var conseil = new Article
        {
            AuthorUserId = ApiFactory.UserA,
            Slug = "http-conseil",
            Title = "Conseil HTTP",
            TypeId = 1,
            Summary = "Résumé conseil.",
            Body = "Contenu conseil.",
            Status = ArticleStatus.Published,
            PublishedAt = DateTime.UtcNow.AddDays(-2)
        };
        conseil.ArticleTags.Add(new ArticleTag { Tag = tag });

        var science = new Article
        {
            AuthorUserId = ApiFactory.UserA,
            Slug = "http-science",
            Title = "Science HTTP",
            TypeId = 3,
            Summary = "Résumé science.",
            Body = "Contenu science.",
            Status = ArticleStatus.Published,
            PublishedAt = DateTime.UtcNow.AddDays(-1)
        };

        db.Articles.AddRange(conseil, science);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Barre_de_filtres_masque_les_etiquettes_et_active_l_auto_application()
    {
        await SeedPublishedArticlesAsync();
        using var client = factory.ClientFor(null, "fr");

        var response = await client.GetAsync("/Articles");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(@"<form[^>]*data-st-auto-filter[^>]*>", html);
        Assert.Matches(@"<legend[^>]*class=""[^""]*visually-hidden[^""]*""[^>]*>", html);
        Assert.Matches(@"<label[^>]*class=""[^""]*visually-hidden[^""]*""[^>]*for=""st-tag""[^>]*>", html);
        Assert.Contains("/js/pages/articles.js", html);

        // Le bouton Appliquer existe uniquement en repli <noscript> (aucun bouton submit visible avec JS)
        Assert.Matches(@"<noscript>[\s\S]*?<button[^>]*type=""submit""[^>]*>", html);
        var withoutNoscript = Regex.Replace(html, @"<noscript>[\s\S]*?</noscript>", string.Empty);
        var filterForm = Regex.Match(withoutNoscript, @"<form[^>]*data-st-auto-filter[\s\S]*?</form>").Value;
        Assert.NotEmpty(filterForm);
        Assert.DoesNotContain("type=\"submit\"", filterForm);
    }

    [Fact]
    public async Task Filtre_par_type_filtre_les_articles_et_affiche_effacer_les_filtres()
    {
        await SeedPublishedArticlesAsync();
        using var client = factory.ClientFor(null, "fr");

        var response = await client.GetAsync("/Articles?type=1");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Conseil HTTP", html);
        Assert.DoesNotContain("Science HTTP", html);
        Assert.Matches(@"<a[^>]*class=""[^""]*btn-st-ghost[^""]*""[^>]*href=""/Articles""[^>]*>", html);
    }
}
