using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Api;
namespace sleeptracker.Tests.Writers;

/// <summary>Page membre et fiche admin après un refus (#65), en FR / EN / ES.</summary>
public sealed class WriterReapplyHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

    private async Task<(HttpClient Client, string Id)> Login(string role, string culture)
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@reapply.test";
        string id;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
            var user = new AppUser { UserName = email, Email = email, DateOfBirth = new(2000, 1, 1), Timezone = "UTC", TargetSleepHours = 8, Goal = "Test" };
            Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            id = user.Id;
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Input.Email"] = email, ["Input.Password"] = "MotDePasse123!", ["__RequestVerificationToken"] = Token(page) }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, id);
    }

    private async Task<List<int>> Rejected(string userId, params int[] daysAgo)
    {
        using var db = factory.NewDb();
        var list = daysAgo.Select(d => new WriterApplication { UserId = userId, Motivation = "Motivation", Status = WriterApplicationStatus.Rejected,
            SubmittedAt = DateTime.UtcNow.AddDays(-d - 1), DecidedAt = DateTime.UtcNow.AddDays(-d), RejectionReason = "Motif du refus" }).ToList();
        db.WriterApplications.AddRange(list); await db.SaveChangesAsync();
        return list.Select(a => a.Id).ToList();
    }

    // L'écran React (issue #86) rédige les messages à partir de l'admissibilité renvoyée par /api/writer-applications
    private async Task<JsonElement> MineAsync(string userId)
    {
        using var api = factory.ClientFor(userId);
        using var json = JsonDocument.Parse(await api.GetStringAsync("/api/writer-applications"));
        return json.RootElement.Clone();
    }

    [Fact]
    public async Task Apres_un_refus_l_API_donne_la_date_puis_rouvre_le_depot()
    {
        var (client, id) = await Login("User", "fr");
        client.Dispose();
        await Rejected(id, 1);
        var mine = await MineAsync(id);
        Assert.Equal("Rejected", mine.GetProperty("application").GetProperty("status").GetString());
        Assert.Equal("Motif du refus", mine.GetProperty("application").GetProperty("rejectionReason").GetString());
        var eligibility = mine.GetProperty("eligibility");
        Assert.Equal("ReapplyTooSoon", eligibility.GetProperty("blocker").GetString());
        Assert.True(eligibility.GetProperty("reapplyAt").GetDateTime() > DateTime.UtcNow);

        // Délai écoulé : le dépôt est de nouveau possible, avec le nombre de candidatures restantes
        var (client2, id2) = await Login("User", "fr");
        client2.Dispose();
        await Rejected(id2, 20);
        eligibility = (await MineAsync(id2)).GetProperty("eligibility");
        Assert.Equal(JsonValueKind.Null, eligibility.GetProperty("blocker").ValueKind);
        Assert.Equal(4, eligibility.GetProperty("remaining").GetInt32());
    }

    [Fact]
    public async Task Limite_atteinte_bloque_le_depot()
    {
        var (client, id) = await Login("User", "fr");
        client.Dispose();
        await Rejected(id, 200, 150, 100, 60, 30);
        var eligibility = (await MineAsync(id)).GetProperty("eligibility");
        Assert.Equal("LimitReached", eligibility.GetProperty("blocker").GetString());
        Assert.Equal(0, eligibility.GetProperty("remaining").GetInt32());
        Assert.Equal(5, eligibility.GetProperty("max").GetInt32());
    }

    [Fact]
    public async Task La_fiche_admin_indique_le_rang_de_la_candidature()
    {
        var (_, applicant) = await Login("User", "fr");
        var ids = await Rejected(applicant, 30, 10);
        var (admin, _) = await Login("AdminUtilisateur", "fr");
        var html = WebUtility.HtmlDecode(await admin.GetStringAsync($"/Admin/WriterApplications/{ids[1]}"));
        Assert.Contains("Candidature n° 2 de ce compte", html);
    }

    [Theory]
    [InlineData("WriterApplications:ReapplyDelayDays", "-1")]
    [InlineData("WriterApplications:ReapplyDelayDays", "366")]
    [InlineData("WriterApplications:MaxApplications", "0")]
    [InlineData("WriterApplications:MaxApplications", "21")]
    public void Configuration_invalide_bloque_le_demarrage(string key, string value)
    {
        using var invalid = factory.WithWebHostBuilder(b => b.UseSetting(key, value));
        Assert.Throws<OptionsValidationException>(() => invalid.Server);
    }
}
