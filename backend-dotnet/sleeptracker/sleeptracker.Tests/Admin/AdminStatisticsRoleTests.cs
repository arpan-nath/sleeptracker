using Microsoft.Extensions.DependencyInjection;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminStatisticsRoleTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("SuperAdmin", true, true, true, true)]
    [InlineData("AdminUtilisateur", true, true, false, false)]
    [InlineData("GestionnaireAdministrateur", true, false, false, false)]
    [InlineData("AdminArticle", false, false, false, true)]
    [InlineData("AdminMateriel", false, false, false, false)]
    public async Task Services_et_json_exposent_uniquement_les_indicateurs_autorises(string role, bool accounts, bool reports, bool credits, bool articles)
    {
        var user = await TestAccounts.CreateAsync(factory, role);
        using var scope = factory.Services.CreateScope();
        var overview = await scope.ServiceProvider.GetRequiredService<IAdminOverviewService>().GetAsync(user.Id);
        Assert.Equal(accounts, overview.Registrations.HasValue);
        Assert.Equal(reports, overview.GeneratedReports.HasValue);
        Assert.Equal(credits, overview.SoldCredits.HasValue);
        var stats = await scope.ServiceProvider.GetRequiredService<AdminStatisticsService>().GetAsync(user.Id, null, null, StatisticsPeriod.Day, default);
        Assert.All(stats.Points, p => {
            Assert.Equal(accounts, p.Registrations.HasValue);
            Assert.Equal(accounts, p.ActiveAccounts.HasValue);
            Assert.Equal(reports, p.Reports.HasValue);
            Assert.Equal(credits, p.Credits.HasValue);
            Assert.Equal(articles, p.ArticleViews.HasValue);
        });
        if (!articles) Assert.Empty(stats.Articles);
        var allowedLabels = new List<string>();
        if (accounts) allowedLabels.AddRange(["Registered accounts", "Active accounts"]);
        if (reports) allowedLabels.Add("Completed reports");
        if (credits) allowedLabels.Add("Credits sold");
        if (articles) allowedLabels.Add("Article views");
        Assert.Equal(allowedLabels.Order(), stats.Comparison!.Metrics.Select(m => m.Label).Order());
        using var client = await TestAccounts.LoginAsync(factory, user);
        var html = await client.GetStringAsync("/Admin");
        var hasStats = accounts || reports || credits || articles;
        Assert.Equal(hasStats, html.Contains("id=\"st-admin-stats-data\""));
        if (hasStats)
        {
            var json = html.Split("id=\"st-admin-stats-data\">")[1].Split("</script>")[0];
            using var parsed = System.Text.Json.JsonDocument.Parse(json);
            Assert.Equal((accounts ? 2 : 0) + (reports ? 1 : 0) + (credits ? 1 : 0) + (articles ? 1 : 0), parsed.RootElement.GetProperty("series").GetArrayLength());
        }
    }

    [Fact]
    public async Task Roles_cumules_et_retrait_sont_relus_en_base()
    {
        var user = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<sleeptracker.Models.AppUser>>();
        var tracked = (await users.FindByIdAsync(user.Id))!;
        Assert.True((await users.AddToRoleAsync(tracked, "AdminArticle")).Succeeded);
        var service = scope.ServiceProvider.GetRequiredService<AdminStatisticsService>();
        var stats = await service.GetAsync(user.Id, null, null, StatisticsPeriod.Day, default);
        Assert.True(stats.Access!.Articles);
        Assert.True(stats.Access.Accounts);
        Assert.False(stats.Access.Credits);
        Assert.True((await users.RemoveFromRoleAsync(tracked, "AdminArticle")).Succeeded);
        Assert.False((await service.GetAsync(user.Id, null, null, StatisticsPeriod.Day, default)).Access!.Articles);
    }

    [Theory]
    [InlineData("User")]
    [InlineData("Redacteur")]
    public async Task Services_refusent_un_compte_non_admin(string role)
    {
        var user = await TestAccounts.CreateAsync(factory, role);
        using var scope = factory.Services.CreateScope();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => scope.ServiceProvider.GetRequiredService<IAdminOverviewService>().GetAsync(user.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => scope.ServiceProvider.GetRequiredService<AdminStatisticsService>().GetAsync(user.Id, null, null, StatisticsPeriod.Day, default));
    }
}
