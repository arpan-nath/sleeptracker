using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class SiteActivityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Collecte_deduplique_le_compte_mais_compte_les_rechargements_publics()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var slug = "visites-" + Guid.NewGuid().ToString("N");
        var article = new Article { AuthorUserId = user.Id, TypeId = 1, Title = "Test", Slug = slug, Summary = "Test", Body = "Test", Status = ArticleStatus.Published, PublishedAt = DateTime.UtcNow.AddDays(-1) };
        db.Articles.Add(article);
        await db.SaveChangesAsync();
        var syntheticStart = DateTime.UtcNow.AddDays(-210);
        db.SiteActivityCollections.Add(new() { Id = 78, StartedAt = syntheticStart });
        await db.SaveChangesAsync();
        var recorder = scope.ServiceProvider.GetRequiredService<SiteActivityRecorder>();
        await recorder.RecordAsync(user.Id, slug, default);
        await recorder.RecordAsync(user.Id, slug, default);
        await recorder.RecordAsync(null, slug, default);
        Assert.NotNull(await db.SiteActivityCollections.FindAsync(1));
        Assert.Equal(syntheticStart, (await db.SiteActivityCollections.FindAsync(78))!.StartedAt);
        Assert.Equal(1, await db.AccountActivityDays.CountAsync(a => a.UserId == user.Id));
        Assert.Equal(3, await db.ArticleVisitDays.Where(a => a.ArticleId == article.Id).SumAsync(a => a.Views));
        article.Status = ArticleStatus.Draft;
        await db.SaveChangesAsync();
        await recorder.RecordAsync(null, slug, default);
        Assert.Equal(3, await db.ArticleVisitDays.Where(a => a.ArticleId == article.Id).SumAsync(a => a.Views));
    }
}
