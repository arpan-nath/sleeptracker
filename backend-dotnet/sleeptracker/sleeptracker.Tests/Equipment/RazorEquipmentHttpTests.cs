// RazorEquipmentHttpTests : page publique /Equipment — sélection multi-catégories, rétrocompatibilité ?categoryId=X,
// étiquette masquée (.visually-hidden) et auto-application progressive (data-st-auto-filter, <noscript>).
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Equipment;

public sealed class RazorEquipmentHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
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
    public async Task Barre_de_filtres_utilise_des_cases_a_cocher_et_l_auto_application()
    {
        await SeedEquipmentAsync();
        using var client = factory.ClientFor(null, "fr");

        var response = await client.GetAsync("/Equipment");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(@"<form[^>]*data-st-auto-filter[^>]*>", html);
        Assert.Matches(@"<legend[^>]*class=""[^""]*visually-hidden[^""]*""[^>]*>", html);
        Assert.Matches(@"<input[^>]*type=""checkbox""[^>]*name=""categoryIds""[^>]*value=""1""[^>]*>", html);
        var allLink = Regex.Match(html, @"<a\b[^>]*data-st-filter-all[^>]*>").Value;
        Assert.NotEmpty(allLink);
        Assert.Contains(@"aria-current=""true""", allLink);
        Assert.Contains("/js/pages/equipment.js", html);

        // Bouton Appliquer seulement dans <noscript>
        Assert.Matches(@"<noscript>[\s\S]*?<button[^>]*type=""submit""[^>]*>", html);
        var withoutNoscript = Regex.Replace(html, @"<noscript>[\s\S]*?</noscript>", string.Empty);
        var filterForm = Regex.Match(withoutNoscript, @"<form[^>]*data-st-auto-filter[\s\S]*?</form>").Value;
        Assert.NotEmpty(filterForm);
        Assert.DoesNotContain("type=\"submit\"", filterForm);
        Assert.DoesNotContain("st-filters__clear", filterForm);
    }

    [Fact]
    public async Task Filtre_multi_categories_renvoie_les_produits_des_categories_cochees()
    {
        await SeedEquipmentAsync();
        using var client = factory.ClientFor(null, "fr");

        var response = await client.GetAsync("/Equipment?categoryIds=1&categoryIds=2");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Masque-Http-Cat1", html);
        Assert.Contains("Oreiller-Http-Cat2", html);
        Assert.DoesNotContain("Diffuseur-Http-Cat3", html);
        Assert.Matches(@"<input[^>]*name=""categoryIds""[^>]*value=""1""[^>]*checked", html);
        Assert.Matches(@"<input[^>]*name=""categoryIds""[^>]*value=""2""[^>]*checked", html);
        Assert.DoesNotMatch(@"<input[^>]*name=""categoryIds""[^>]*value=""3""[^>]*checked", html);
        var allLink = Regex.Match(html, @"<a\b[^>]*data-st-filter-all[^>]*>").Value;
        Assert.NotEmpty(allLink);
        Assert.DoesNotContain(@"aria-current=""true""", allLink);
        Assert.Contains("st-filters__clear", html);
    }

    [Fact]
    public async Task Retrocompatibilite_parametre_unique_categoryId_et_fusion_avec_categoryIds()
    {
        await SeedEquipmentAsync();
        using var client = factory.ClientFor(null, "fr");

        var single = await client.GetAsync("/Equipment?categoryId=2");
        var singleHtml = WebUtility.HtmlDecode(await single.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, single.StatusCode);
        Assert.DoesNotContain("Masque-Http-Cat1", singleHtml);
        Assert.Contains("Oreiller-Http-Cat2", singleHtml);
        Assert.DoesNotContain("Diffuseur-Http-Cat3", singleHtml);
        Assert.Matches(@"<input[^>]*name=""categoryIds""[^>]*value=""2""[^>]*checked", singleHtml);

        var merged = await client.GetAsync("/Equipment?categoryId=1&categoryIds=3");
        var mergedHtml = WebUtility.HtmlDecode(await merged.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        Assert.Contains("Masque-Http-Cat1", mergedHtml);
        Assert.DoesNotContain("Oreiller-Http-Cat2", mergedHtml);
        Assert.Contains("Diffuseur-Http-Cat3", mergedHtml);
    }

    [Fact]
    public async Task Membre_connecte_peut_aimer_un_produit_depuis_la_page_Razor()
    {
        await SeedEquipmentAsync();
        int itemId;
        await using (var db = factory.NewDb())
            itemId = db.Equipment.Single(e => e.Name == "Masque-Http-Cat1").Id;

        const string password = "MotDePasse123!";
        var email = $"equip-member-{Guid.NewGuid():N}@test.local";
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

        var pageHtml = await client.GetStringAsync("/Equipment");
        Assert.Contains("data-st-like-form", pageHtml);
        var token = Regex.Match(pageHtml, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value;

        var likeReq = new HttpRequestMessage(HttpMethod.Post, $"/Equipment/{itemId}/like")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token })
        };
        likeReq.Headers.Accept.ParseAdd("application/json");
        var likeRes = await client.SendAsync(likeReq);
        Assert.Equal(HttpStatusCode.OK, likeRes.StatusCode);
        Assert.Contains("\"liked\":true", await likeRes.Content.ReadAsStringAsync());
    }
}
