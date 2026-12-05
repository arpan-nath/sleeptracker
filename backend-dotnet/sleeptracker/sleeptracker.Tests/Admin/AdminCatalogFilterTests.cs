using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminCatalogFilterTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Catalogues_paginent_apres_filtrage_et_conservent_les_parametres()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var prefix = "page-" + Guid.NewGuid().ToString("N");
        for (var i = 0; i < 46; i++)
        {
            db.Articles.Add(new Article { AuthorUserId=actor.Id, TypeId=i<23?1:2, Title=prefix, Slug=prefix+"-"+i, Summary="test", Body="test", Status=ArticleStatus.Draft });
            db.Equipment.Add(new sleeptracker.Models.Equipment { Name=prefix, CategoryId=i<23?1:2, Description="test", AffiliateUrl="https://example.com" });
        }
        await db.SaveChangesAsync();
        var articles = scope.ServiceProvider.GetRequiredService<IAdminArticleService>();
        var equipment = scope.ServiceProvider.GetRequiredService<IAdminEquipmentService>();
        var a1 = await articles.GetPageAsync(1, search:prefix, state:"Draft", typeId:1);
        var a2 = await articles.GetPageAsync(99, search:prefix, state:"Draft", typeId:1);
        Assert.Equal(23,a1.Total); Assert.Equal(20,a1.Items.Count); Assert.Equal(2,a2.Page); Assert.Equal(3,a2.Items.Count);
        Assert.Equal(23,a1.Items.Concat(a2.Items).Select(a=>a.Id).Distinct().Count());
        var e1 = await equipment.GetPageAsync(-1, search:prefix, categoryId:1);
        var e2 = await equipment.GetPageAsync(2, search:prefix, categoryId:1);
        Assert.Equal(23,e1.Total); Assert.Equal(1,e1.Page); Assert.Equal(20,e1.Items.Count); Assert.Equal(3,e2.Items.Count);
        Assert.Equal(23,e1.Items.Concat(e2.Items).Select(e=>e.Id).Distinct().Count());
        var empty = await equipment.GetPageAsync(99, search:prefix+"absent");
        Assert.Equal(1,empty.Page); Assert.Equal(1,empty.PageCount); Assert.Empty(empty.Items);
        using var client = await TestAccounts.LoginAsync(factory, actor);
        foreach (var path in new[] { "/Admin/Articles?search="+prefix+"&state=Draft&typeId=1", "/Admin/Equipment?search="+prefix+"&categoryId=1" })
        {
            var html = await client.GetStringAsync(path);
            var link = System.Text.RegularExpressions.Regex.Match(html, "data-st-live-page href=\"([^\"]+)\"").Groups[1].Value;
            Assert.NotEmpty(link);
            link = System.Net.WebUtility.HtmlDecode(link);
            Assert.Contains("page=2",link); Assert.Contains("search="+prefix,link);
            Assert.Contains(path.Contains("Articles") ? "typeId=1" : "categoryId=1",link);
            Assert.Equal(System.Net.HttpStatusCode.OK,(await client.GetAsync(link)).StatusCode);
        }
    }

    [Fact]
    public async Task Articles_combinent_titre_slug_type_et_etat_sans_confondre_publication_et_planification()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var prefix = "filtre-" + Guid.NewGuid().ToString("N");
        db.Articles.AddRange(
            new Article { AuthorUserId = actor.Id, TypeId = 1, Title = prefix + " draft", Slug = prefix + "-draft", Summary = "test", Body = "test", Status = ArticleStatus.Draft },
            new Article { AuthorUserId = actor.Id, TypeId = 2, Title = prefix + " future", Slug = prefix + "-future", Summary = "test", Body = "test", Status = ArticleStatus.Published, PublishedAt = DateTime.UtcNow.AddDays(5) });
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IAdminArticleService>();
        Assert.Single(await service.GetListAsync(search: prefix.ToUpperInvariant(), state: "Draft", typeId: 1));
        Assert.Empty(await service.GetListAsync(search: prefix, state: "Draft", typeId: 2));
        Assert.Empty(await service.GetListAsync(search: prefix, state: "Published"));
        Assert.Single(await service.GetListAsync(search: prefix + "-future", state: "Scheduled"));
        using var client = await TestAccounts.LoginAsync(factory, actor);
        var html = await client.GetStringAsync("/Admin/Articles?search=" + prefix + "&state=Draft&typeId=1");
        Assert.Contains(prefix + " draft", html);
        Assert.DoesNotContain(prefix + " future", html);
        Assert.Contains("data-st-live-filter", html);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await client.GetAsync("/Admin/Articles?state=unknown")).StatusCode);
    }

    [Fact]
    public async Task Materiel_combine_nom_et_categorie_et_conserve_les_filtres_sans_resultat()
    {
        var actor = await TestAccounts.CreateAsync(factory, "AdminMateriel");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var prefix = "produit-" + Guid.NewGuid().ToString("N");
        db.Equipment.AddRange(
            new sleeptracker.Models.Equipment { Name = prefix + " premier", CategoryId = 1, Description = "test", AffiliateUrl = "https://example.com/1" },
            new sleeptracker.Models.Equipment { Name = prefix + " second", CategoryId = 2, Description = "test", AffiliateUrl = "https://example.com/2" });
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IAdminEquipmentService>();
        Assert.Single(await service.GetListAsync(search: prefix.ToUpperInvariant(), categoryId: 1));
        Assert.Empty(await service.GetListAsync(search: prefix + " premier", categoryId: 2));
        using var client = await TestAccounts.LoginAsync(factory, actor);
        var html = await client.GetStringAsync("/Admin/Equipment?search=" + prefix + "&categoryId=99999");
        Assert.Contains("data-st-live-filter", html);
        Assert.Contains("catalog-category", html);
        Assert.DoesNotContain(prefix + " premier", html);
    }
}
