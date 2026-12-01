using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminUserFilterTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Recherche_combine_courriel_role_et_statut_avant_pagination()
    {
        var mixed = await TestAccounts.CreateAsync(factory, "User", "AdminArticle");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == mixed.Id);
        user.Status = AccountStatus.Suspended;
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IAdminUserService>();
        var found = await service.SearchAsync(mixed.Email, 99, roleFilter: "AdminArticle", status: AccountStatus.Suspended);
        Assert.Equal(mixed.Id, Assert.Single(found.Users).Id);
        Assert.Equal(1, found.Page);
        Assert.Equal(1, found.Total);
        Assert.Empty((await service.SearchAsync(mixed.Email, 1, roleFilter: "SuperAdmin")).Users);
        Assert.Empty((await service.SearchAsync(mixed.Email, 1, status: AccountStatus.Active)).Users);
        Assert.Empty((await service.SearchAsync(null, 1, roleFilter: "role-inconnu")).Users);
    }

    [Fact]
    public async Task Page_expose_les_filtres_et_refuse_un_statut_invalide()
    {
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var client = await TestAccounts.LoginAsync(factory, admin);
        var html = await client.GetStringAsync("/Admin/Users?roleFilter=User&status=Suspended");
        Assert.Contains("data-st-live-filter", html);
        Assert.Contains("value=\"Suspended\" selected=\"selected\"", html);
        Assert.Contains("value=\"User\" selected=\"selected\"", html);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await client.GetAsync("/Admin/Users?status=999")).StatusCode);
    }
}
