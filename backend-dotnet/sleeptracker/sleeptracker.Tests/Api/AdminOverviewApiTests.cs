using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

/// <summary>
/// Accueil de l'administration React (issue #86) : rôles relus en base pour chaque requête, mêmes droits que /Admin,
/// et /api/account/access ouvert aux comptes administratifs purs pour choisir l'espace.
/// </summary>
public sealed class AdminOverviewApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    [Fact]
    public async Task Admin_pur_lit_ses_sections_et_l_accueil_mais_pas_l_espace_usager()
    {
        var admin = await TestAccounts.CreateAsync(factory, "AdminArticle");
        using var api = factory.ClientFor(admin.Id);

        using var accessResponse = await api.GetAsync("/api/account/access");
        Assert.Equal(HttpStatusCode.OK, accessResponse.StatusCode);
        var access = await JsonAsync(accessResponse);
        Assert.False(access.GetProperty("hasUserSpace").GetBoolean());
        var sections = access.GetProperty("administration");
        Assert.True(sections.GetProperty("articles").GetBoolean());
        Assert.False(sections.GetProperty("users").GetBoolean());
        Assert.False(sections.GetProperty("audit").GetBoolean());

        using var overview = await api.GetAsync("/api/admin/overview");
        Assert.Equal(HttpStatusCode.OK, overview.StatusCode);
        var body = await JsonAsync(overview);
        // AdminArticle : file des articles, sans comptes, rapports, crédits ni audit
        Assert.Equal(JsonValueKind.Null, body.GetProperty("registrations").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("soldCredits").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("queues").GetProperty("pendingArticles").ValueKind);
        Assert.False(body.GetProperty("canViewAudit").GetBoolean());

        using var user = await api.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, user.StatusCode);
        Assert.Equal("admin", Assert.Single(user.Headers.GetValues("X-SleepTrack-Space")));
    }

    [Fact]
    public async Task Membre_simple_refuse_et_sans_jeton_401()
    {
        var member = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(member.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync("/api/admin/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync("/api/admin/statistics")).StatusCode);
        var access = await JsonAsync(await api.GetAsync("/api/account/access"));
        Assert.True(access.GetProperty("hasUserSpace").GetBoolean());
        Assert.Equal(JsonValueKind.Null, access.GetProperty("administration").ValueKind);

        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/overview")).StatusCode);
    }

    [Fact]
    public async Task Role_retire_ou_compte_suspendu_coupe_l_acces_tout_de_suite()
    {
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(admin.Id);
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/admin/overview")).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var stored = await users.FindByIdAsync(admin.Id);
            await users.RemoveFromRoleAsync(stored!, "SuperAdmin");
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync("/api/admin/overview")).StatusCode);

        var other = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var stored = await users.FindByIdAsync(other.Id);
            stored!.Status = AccountStatus.Suspended;
            await users.UpdateAsync(stored);
        }
        using var suspended = factory.ClientFor(other.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await suspended.GetAsync("/api/admin/overview")).StatusCode);
    }

    [Fact]
    public async Task SuperAdmin_voit_tous_les_totaux_et_l_audit_recent()
    {
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(admin.Id);
        var body = await JsonAsync(await api.GetAsync("/api/admin/overview"));
        Assert.True(body.GetProperty("registrations").GetInt64() >= 1);
        Assert.Equal(JsonValueKind.Number, body.GetProperty("soldCredits").ValueKind);
        Assert.True(body.GetProperty("canViewAudit").GetBoolean());
        Assert.Equal(JsonValueKind.Array, body.GetProperty("recentAudit").ValueKind);
    }

    [Fact]
    public async Task Statistiques_valident_comme_le_formulaire_Razor()
    {
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(admin.Id, "fr");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        using var ok = await api.GetAsync($"/api/admin/statistics?from={today.AddDays(-6):yyyy-MM-dd}&to={today:yyyy-MM-dd}&period=Day");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var stats = await JsonAsync(ok);
        Assert.Equal(7, stats.GetProperty("points").GetArrayLength());
        Assert.True(stats.GetProperty("access").GetProperty("credits").GetBoolean());

        using var future = await api.GetAsync($"/api/admin/statistics?from={today:yyyy-MM-dd}&to={today.AddDays(2):yyyy-MM-dd}&period=Day");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, future.StatusCode);
        Assert.True((await JsonAsync(future)).GetProperty("errors").TryGetProperty("to", out _));

        using var custom = await api.GetAsync($"/api/admin/statistics?from={today.AddDays(-6):yyyy-MM-dd}&to={today:yyyy-MM-dd}&period=Day&comparisonMode=Custom");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, custom.StatusCode);
        var errors = (await JsonAsync(custom)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("referenceFrom", out _));
        Assert.True(errors.TryGetProperty("referenceTo", out _));
    }
}
