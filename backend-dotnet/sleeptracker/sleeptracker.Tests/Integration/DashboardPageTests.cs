// Tableau de bord en direct (issue #66) : dashboard.js relit la page pour la période affichée et remplace tout le
// tableau de bord. Ces tests vérifient ce que le script attend du rendu Razor : l'état vide donne l'adresse de
// Chart.js (graphiques créés à la première nuit reçue en direct), et les deux états exposent les blocs JSON relus.
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class DashboardPageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";
    private const string ChartJs = "https://cdn.jsdelivr.net/npm/chart.js@4.4.7/dist/chart.umd.min.js";

    [Fact]
    public async Task Etat_vide_prepare_la_premiere_nuit_en_direct()
    {
        var (client, _) = await SignedInAsync();

        var response = await client.GetAsync("/Dashboard");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("st-empty", html);
        // Série et défis (#53) : seulement quand il y a des nuits
        Assert.DoesNotContain("st-streaks", html);
        // Une seule région de statut (celle de _ScoreLive, hors du bloc remplacé) : le retour à l'état vide est annoncé
        Assert.Single(LiveStatus().Matches(html));
        Assert.Contains("id=\"st-dash-text\"", html);
        Assert.Contains("id=\"st-dash-data\"", html);
        // Pas de graphique à l'état vide : Chart.js n'est pas chargé, mais son adresse est fournie au script
        Assert.DoesNotContain($"<script src=\"{ChartJs}\"", html);
        Assert.Contains($"\"chartJs\":\"{ChartJs}\"", html);
        Assert.Contains("st:score-updated", await client.GetStringAsync("/js/pages/dashboard.js"));
    }

    [Fact]
    public async Task Avec_des_nuits_les_graphiques_et_le_statut_sont_rendus()
    {
        var (client, email) = await SignedInAsync();
        await AddNightAsync(email);

        var html = await client.GetStringAsync("/Dashboard?period=30");

        Assert.DoesNotContain("st-empty", html);
        Assert.Contains($"<script src=\"{ChartJs}\"", html);
        Assert.Contains("id=\"st-chart-score\"", html);
        Assert.Single(LiveStatus().Matches(html));
        // Texte visible « Score mis à jour à HH:MM » dans la carte, distinct de la région annoncée
        Assert.Contains("data-st-score-updated", html);
        // La période demandée est celle marquée active dans le sélecteur (le lien du header est aussi aria-current)
        Assert.Matches(ActivePeriod30(), html);
        // Série et défis (#53) : nuit d'hier seulement → série d'un jour, défis en attente (moins de 3 nuits)
        Assert.Contains("id=\"st-streaks-title\"", html);
        Assert.Matches(StreakOfOne(), html);
        Assert.Contains("st-challenges__wait", html);
        Assert.Equal(3, ChallengeItem().Matches(html).Count);
    }

    private async Task AddNightAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = db.Users.Single(u => u.Email == email);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.SleepEntries.Add(new SleepEntry
        {
            UserId = user.Id, Date = today.AddDays(-1), Bedtime = new TimeOnly(22, 30), WakeTime = new TimeOnly(7, 0),
            SleepOnsetMinutes = 15, Awakenings = 1, QualityRating = 8, RefreshmentRating = 7
        });
        await db.SaveChangesAsync();
    }

    private async Task<(HttpClient Client, string Email)> SignedInAsync()
    {
        _ = factory.Server;
        var email = $"tableau-{Guid.NewGuid():N}@test.local";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "User")).Succeeded);
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var login = await client.GetStringAsync("/Identity/Account/Login");
        var response = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email, ["Input.Password"] = Password, ["__RequestVerificationToken"] = Token(login)
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (client, email);
    }

    private static string Token(string page) => AntiforgeryToken().Match(page).Groups[1].Value;

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<a class=\"st-period__link\" href=\"/Dashboard\\?period=30\"\\s+aria-current=\"page\">")]
    private static partial Regex ActivePeriod30();

    [GeneratedRegex("<strong>1</strong>")]
    private static partial Regex StreakOfOne();

    [GeneratedRegex("data-st-challenge=\"(bedtime|wake|weekend)\"")]
    private static partial Regex ChallengeItem();

    [GeneratedRegex("data-st-score-live")]
    private static partial Regex LiveStatus();
}
