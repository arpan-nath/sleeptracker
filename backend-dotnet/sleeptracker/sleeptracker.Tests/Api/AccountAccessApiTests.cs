using System.Net;
using System.Text.Json;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

/// <summary>GET /api/account/access : ce que l'en-tête React affiche pour le compte (issue #86).</summary>
public sealed class AccountAccessApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<JsonElement> GetAsync(string userId)
    {
        using var api = factory.ClientFor(userId);
        using var response = await api.GetAsync("/api/account/access");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    [Fact]
    public async Task Membre_simple_ni_redacteur_ni_administration()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        var access = await GetAsync(user.Id);
        Assert.False(access.GetProperty("canAccessAdministration").GetBoolean());
        Assert.False(access.GetProperty("isWriter").GetBoolean());
        Assert.Equal(user.UserName!.Split('@')[0], access.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Redacteur_voit_mes_articles()
    {
        var user = await TestAccounts.CreateAsync(factory, "User", "Redacteur");
        var access = await GetAsync(user.Id);
        Assert.True(access.GetProperty("isWriter").GetBoolean());
        Assert.False(access.GetProperty("canAccessAdministration").GetBoolean());
    }

    [Fact]
    public async Task Compte_mixte_peut_passer_a_l_administration()
    {
        var user = await TestAccounts.CreateAsync(factory, "AdminArticle", "User");
        var access = await GetAsync(user.Id);
        Assert.True(access.GetProperty("canAccessAdministration").GetBoolean());
        Assert.False(access.GetProperty("isWriter").GetBoolean());
    }

    [Fact]
    public async Task Sans_jeton_refuse()
    {
        using var api = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/account/access")).StatusCode);
    }
}
