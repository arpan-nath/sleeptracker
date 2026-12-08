// ArticlesHttpTests : page publique /Articles — filtres accessibles (.visually-hidden),
// auto-application progressive (data-st-auto-filter, bouton Appliquer dans <noscript>) et réinitialisation.
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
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

    [Fact]
    public async Task Detail_article_affiche_jaime_et_commentaires_et_permet_a_un_membre_de_commenter_et_d_aimer()
    {
        await SeedPublishedArticlesAsync();
        const string password = "MotDePasse123!";
        var email = $"article-member-{Guid.NewGuid():N}@test.local";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1)
            };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "User")).Succeeded);
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var loginPage = await client.GetStringAsync("/Identity/Account/Login");
        var loginToken = Regex.Match(loginPage, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value;
        var loginRes = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = loginToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, loginRes.StatusCode);

        var detailHtml = await client.GetStringAsync("/Articles/http-conseil");
        Assert.Contains("id=\"comments\"", detailHtml);
        Assert.Contains("data-st-like-form", detailHtml);

        var token = Regex.Match(detailHtml, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value;
        var likeReq = new HttpRequestMessage(HttpMethod.Post, "/Articles/http-conseil/like")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token })
        };
        likeReq.Headers.Accept.ParseAdd("application/json");
        var likeRes = await client.SendAsync(likeReq);
        Assert.Equal(HttpStatusCode.OK, likeRes.StatusCode);
        Assert.Contains("\"liked\":true", await likeRes.Content.ReadAsStringAsync());

        var commentRes = await client.PostAsync("/Articles/http-conseil/comments", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["content"] = "Très bon article sur le sommeil.",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, commentRes.StatusCode);

        var afterHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Articles/http-conseil"));
        Assert.Contains("Très bon article sur le sommeil.", afterHtml);
        Assert.DoesNotContain("@test.local", afterHtml);
    }
}
