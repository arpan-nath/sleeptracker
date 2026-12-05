// Pages « Mon compte » par l'app complète (issue #32) : pages Identity non proposées en 404 (les pages 2FA par défaut sont
// remplacées par celles de l'issue #50), nouvel objectif d'heures
// pris en compte par le score, nouveau fuseau pris en compte par le suivi, export, suppression confirmée par le mot de passe.
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class AccountPagesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";
    private const string Manage = "/Identity/Account/Manage";

    private static DateOnly Day(int daysAgo) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2 - daysAgo);

    [Theory]
    [InlineData("Email")]
    [InlineData("Disable2fa")]
    [InlineData("ResetAuthenticator")]
    [InlineData("GenerateRecoveryCodes")]
    [InlineData("ExternalLogins")]
    [InlineData("DeletePersonalData")]
    [InlineData("DownloadPersonalData")]
    public async Task Les_pages_Identity_non_proposees_repondent_404(string page)
    {
        var (client, _, _) = await SignedInAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Manage}/{page}")).StatusCode);
    }

    [Fact]
    public async Task Le_profil_redirige_vers_l_ecran_React()
    {
        var (client, _, _) = await SignedInAsync();

        var response = await client.GetAsync(Manage);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:5173/app/profile", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("/ChangePassword")]
    [InlineData("/PersonalData")]
    public async Task Les_pages_du_compte_s_affichent_avec_leur_navigation(string page)
    {
        var (client, _, _) = await SignedInAsync();

        var html = await client.GetStringAsync(Manage + page);

        Assert.Contains("st-account__nav", html);
        Assert.Single(H1().Matches(html));
        Assert.DoesNotContain("PhoneNumber", html);
    }

    [Fact]
    public async Task Un_nouvel_objectif_d_heures_change_le_score_et_un_nouveau_fuseau_change_le_jour()
    {
        var (client, userId, email) = await SignedInAsync();
        var api = factory.ClientFor(userId);
        // 23:00 → 05:00 : 6 h au lit, loin d'un objectif de 12 h
        var night = await api.PostAsJsonAsync("/api/sleep-entries", new
        {
            date = Day(0), bedtime = "23:00:00", wakeTime = "05:00:00", sleepOnsetMinutes = 10, awakenings = 0,
            qualityRating = 7, refreshmentRating = 7
        });
        Assert.Equal(HttpStatusCode.Created, night.StatusCode);
        var before = await DurationScoreAsync(userId);

        // Profil enregistré par l'écran React (/api/account/profile, issue #86)
        var saved = await api.PutAsJsonAsync("/api/account/profile", new
        {
            dateOfBirth = "1995-03-04", timezone = "Pacific/Kiritimati", targetSleepHours = 6.0m,
            goal = "Dormir 6 heures", preferredLanguage = "en"
        });

        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.True(await DurationScoreAsync(userId) > before, "Objectif de 8 h → 6 h : la durée doit mieux noter 6 h de sommeil.");
        // UTC+14 : « aujourd'hui » pour le suivi est en avance sur UTC
        var tracking = await client.GetStringAsync("/Tracking");
        var kiritimatiToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Pacific/Kiritimati"));
        Assert.Contains($"max=\"{kiritimatiToday:yyyy-MM-dd}\"", tracking);
        Assert.Contains("c=en|uic=en", Uri.UnescapeDataString(string.Join(";", saved.Headers.GetValues("Set-Cookie"))));
        var profile = await api.GetStringAsync("/api/account/profile");
        Assert.Contains(email, profile);
        Assert.Contains("\"timezone\":\"Pacific/Kiritimati\"", profile);
    }

    [Fact]
    public async Task Profil_invalide_renvoie_les_erreurs_en_422()
    {
        var (_, userId, _) = await SignedInAsync();
        var api = factory.ClientFor(userId);

        var response = await api.PutAsJsonAsync("/api/account/profile", new
        {
            dateOfBirth = "1995-03-04", timezone = "Mars/Olympus", targetSleepHours = 8.0m, goal = "", preferredLanguage = "fr"
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"timezone\"", problem);
        // Message du service, traduit (et non le message anglais du [Required] implicite d'ASP.NET)
        Assert.Contains("Décrivez votre but personnel.", problem);
        Assert.DoesNotContain("field is required", problem);
        await using var db = factory.NewDb();
        Assert.Equal("UTC", await db.Users.Where(u => u.Id == userId).Select(u => u.Timezone).SingleAsync());
    }

    [Fact]
    public async Task Profil_API_exige_un_jeton()
    {
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/account/profile")).StatusCode);
    }

    [Fact]
    public async Task Export_telecharge_un_JSON_de_l_utilisateur()
    {
        var (client, _, email) = await SignedInAsync();
        var page = await client.GetStringAsync($"{Manage}/PersonalData");

        var response = await client.PostAsync($"{Manage}/PersonalData?handler=Download", Form(page, new()));

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(email, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Suppression_exige_le_mot_de_passe_puis_supprime_le_compte_et_deconnecte()
    {
        var (client, userId, email) = await SignedInAsync();
        var page = await client.GetStringAsync($"{Manage}/PersonalData");

        var wrong = await client.PostAsync($"{Manage}/PersonalData?handler=Delete", Form(page, new()
        {
            ["Input.Password"] = "MauvaisMotDePasse1!", ["Input.Confirm"] = "true"
        }));
        var unconfirmed = await client.PostAsync($"{Manage}/PersonalData?handler=Delete", Form(page, new()
        {
            ["Input.Password"] = Password
        }));
        await using (var db = factory.NewDb())
            Assert.True(await db.Users.AnyAsync(u => u.Id == userId));

        var deleted = await client.PostAsync($"{Manage}/PersonalData?handler=Delete", Form(page, new()
        {
            ["Input.Password"] = Password, ["Input.Confirm"] = "true"
        }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfirmed.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        await using (var db = factory.NewDb())
            Assert.False(await db.Users.AnyAsync(u => u.Id == userId));
        // Déconnecté : les pages du compte renvoient vers la connexion
        var after = await client.GetAsync(Manage);
        Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", after.Headers.Location?.PathAndQuery);
        // Et le compte ne peut plus se connecter
        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await anonymous.GetStringAsync("/Identity/Account/Login");
        var retry = await anonymous.PostAsync("/Identity/Account/Login", Form(login, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        }));
        Assert.NotEqual(HttpStatusCode.Redirect, retry.StatusCode);
    }

    // ---------- Outils ----------

    private async Task<(HttpClient Client, string UserId, string Email)> SignedInAsync()
    {
        _ = factory.Server;
        var email = $"compte-{Guid.NewGuid():N}@test.local";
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
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, userId, email);
    }

    private async Task<int> DurationScoreAsync(string userId)
    {
        await using var db = factory.NewDb();
        return await db.SleepScores.Where(s => s.UserId == userId).Select(s => s.DurationScore).SingleAsync();
    }

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<h1[\\s>]")]
    private static partial Regex H1();
}
