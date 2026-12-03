// Liens habitudes → score (évolution #55) dans l'app complète : carte de la page Razor /Tracking/Habits, formulation
// de démonstration (environnement Testing), API /api/habit-links pour React, refus de l'espace usager à un admin.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class HabitLinksTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";

    [Fact]
    public async Task Sans_assez_de_nuits_la_carte_explique_pourquoi()
    {
        var (client, _) = await SignedInAsync();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Tracking/Habits"));

        Assert.Contains("id=\"st-links\"", html);
        Assert.Contains("Pas encore assez de nuits pour comparer", html);
        Assert.Contains("il faut au moins 5 nuits avec et 5 nuits sans sur les 90 derniers jours", html);
        Assert.Contains("pas d’une cause ni d’un diagnostic médical", html);
        Assert.DoesNotContain("data-st-links-url", html);
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/Tracking/Habits/Links/Narrative")).StatusCode);
    }

    [Fact]
    public async Task Avec_assez_de_nuits_la_carte_compare_et_la_formulation_est_demandee()
    {
        var (client, userId) = await SignedInAsync();
        await AddComparableDaysAsync(userId);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Tracking/Habits"));

        Assert.Contains("Alcool (1 verre ou plus)", html);
        Assert.Contains("20 points de moins", html);
        Assert.Contains("Après les jours marqués « Alcool (1 verre ou plus) », votre Score de sommeil moyen est de 70,0/100", html);
        Assert.Contains("data-st-links-url=\"/Tracking/Habits/Links/Narrative\"", html);
        // Les notes ne sont jamais reprises dans la carte (seulement dans l'historique)
        var start = html.IndexOf("id=\"st-links\"", StringComparison.Ordinal);
        var card = html[start..html.IndexOf("st-history", start, StringComparison.Ordinal)];
        Assert.DoesNotContain("Note privée des liens", card);

        var response = await client.GetAsync("/Tracking/Habits/Links/Narrative");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var narrative = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("demo", narrative.GetProperty("source").GetString());
        Assert.Contains("70,0/100", narrative.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Api_donne_les_memes_chiffres_et_la_formulation()
    {
        await AddComparableDaysAsync(ApiFactory.UserB);
        using var client = factory.ClientFor(ApiFactory.UserB, "en");

        var linksResponse = await client.GetAsync("/api/habit-links");
        Assert.Equal(HttpStatusCode.OK, linksResponse.StatusCode);
        Assert.True(linksResponse.Headers.CacheControl?.NoStore);
        var body = await linksResponse.Content.ReadFromJsonAsync<JsonElement>();
        var alcohol = body.GetProperty("links").GetProperty("habits")[0];
        Assert.Equal("alcohol", alcohol.GetProperty("key").GetString());
        Assert.Equal("lower", alcohol.GetProperty("status").GetString());
        Assert.Equal(-20m, alcohol.GetProperty("difference").GetDecimal());
        Assert.True(body.GetProperty("canFormulate").GetBoolean());
        Assert.StartsWith("After days marked “Alcohol (1 drink or more)”", body.GetProperty("text").GetString());

        var narrativeResponse = await client.GetAsync("/api/habit-links/narrative");
        Assert.Equal(HttpStatusCode.OK, narrativeResponse.StatusCode);
        Assert.True(narrativeResponse.Headers.CacheControl?.NoStore);
        var narrative = await narrativeResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("demo", narrative.GetProperty("source").GetString());

        // La langue du client React passe avant celle de la requête ; une langue inconnue est ignorée
        var spanish = await client.GetFromJsonAsync<JsonElement>("/api/habit-links/narrative?lang=es");
        Assert.StartsWith("Después de los días marcados «Alcohol (1 bebida o más)»", spanish.GetProperty("text").GetString());
        var unknown = await client.GetFromJsonAsync<JsonElement>("/api/habit-links?lang=de");
        Assert.StartsWith("After days marked", unknown.GetProperty("text").GetString());

        // Un autre utilisateur ne voit pas ces chiffres
        using var other = factory.ClientFor(ApiFactory.UserA);
        var empty = await other.GetFromJsonAsync<JsonElement>("/api/habit-links");
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("text").ValueKind);
        Assert.Equal(HttpStatusCode.NoContent, (await other.GetAsync("/api/habit-links/narrative")).StatusCode);
    }

    [Fact]
    public async Task Anonyme_et_admin_sont_refuses()
    {
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/habit-links")).StatusCode);
        var page = await anonymous.GetAsync("/Tracking/Habits/Links/Narrative");
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);

        string adminId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync("AdminUtilisateur")) Assert.True((await roles.CreateAsync(new("AdminUtilisateur"))).Succeeded);
            var email = $"liens-admin-{Guid.NewGuid():N}@admin.test";
            var admin = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8, Goal = "Test",
                DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(admin, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(admin, "AdminUtilisateur")).Succeeded);
            adminId = admin.Id;
        }
        using var api = factory.ClientFor(adminId);
        foreach (var path in new[] { "/api/habit-links", "/api/habit-links/narrative" })
        {
            var denied = await api.GetAsync(path);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            Assert.Equal("admin", Assert.Single(denied.Headers.GetValues("X-SleepTrack-Space")));
        }
    }

    /// <summary>5 journées avec alcool (score 70) et 5 sans (score 90), dans les jours précédents.</summary>
    private async Task AddComparableDaysAsync(string userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        for (var d = 2; d < 12; d++)
        {
            var date = today.AddDays(-d);
            var withAlcohol = d < 7;
            db.HabitEntries.Add(new HabitEntry
            {
                UserId = userId, Date = date, AlcoholDrinks = withAlcohol ? 2 : 0, StressLevel = 1,
                Notes = "Note privée des liens"
            });
            db.SleepScores.Add(new SleepScore
            {
                // Nuit qui suit la journée d'habitudes (datée du lendemain, HabitNight)
                UserId = userId, Date = date.AddDays(1), DurationScore = 40, QualityScore = 30, RoutineScore = withAlcohol ? 0 : 20,
                TotalScore = withAlcohol ? 70 : 90, HabitScore = 80, ComponentsJson = "{}"
            });
        }
        await db.SaveChangesAsync();
    }

    private async Task<(HttpClient Client, string UserId)> SignedInAsync()
    {
        _ = factory.Server;
        var email = $"liens-{Guid.NewGuid():N}@test.local";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "User")).Succeeded);
            userId = user.Id;
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var login = await client.GetStringAsync("/Identity/Account/Login");
        var response = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email, ["Input.Password"] = Password,
            ["__RequestVerificationToken"] = AntiforgeryToken().Match(login).Groups[1].Value
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (client, userId);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

}
