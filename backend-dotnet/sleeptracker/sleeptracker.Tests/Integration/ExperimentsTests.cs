// Expériences personnelles (évolution #56) de bout en bout : carte du tableau de bord Razor, lancement et arrêt en POST
// avec antiforgery, API /api/experiments du client React, refus des comptes administratifs (séparation des espaces, #70).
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

public sealed partial class ExperimentsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";

    [Fact]
    public async Task Le_tableau_de_bord_propose_lance_et_arrete_une_experience()
    {
        var (client, email) = await SignedInAsync(role: null);
        await AddNightAsync(email);

        var html = await PageAsync(client);
        Assert.Contains("id=\"st-exp\"", html);
        Assert.Contains("Expériences personnelles", html);
        Assert.Equal(4, StartButtons().Matches(html).Count);

        // Sans jeton antiforgery : refusé
        var forged = await client.PostAsync("/Experiments/Start",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["key"] = "no-screens" }));
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);

        // La période affichée (30 jours) est gardée au retour sur la carte
        var started = await client.PostAsync("/Experiments/Start", Form(html, new() { ["key"] = "no-screens", ["period"] = "30" }));
        Assert.Equal(HttpStatusCode.Redirect, started.StatusCode);
        Assert.Equal("/Dashboard?period=30#st-exp", started.Headers.Location!.ToString());

        html = await PageAsync(client);
        Assert.Contains("Expérience lancée.", html);
        // Message lu avec le titre quand le focus revient sur la carte (#st-exp)
        Assert.Contains("aria-describedby=\"st-exp-status\"", html);
        Assert.Contains("7 soirs sans écran", html);
        Assert.Contains("Première nuit comptée", html);
        Assert.Contains("Arrêter l’expérience", html);
        // Pendant l'expérience, le catalogue n'est plus proposé
        Assert.Empty(StartButtons().Matches(html));
        Assert.Contains("pas un diagnostic médical", html);

        // Le formulaire envoie l'expérience affichée ; une autre clé est refusée sans rien arrêter
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        Assert.Contains($"name=\"startDate\" value=\"{today}\"", html);
        await client.PostAsync("/Experiments/Stop", Form(html, new() { ["key"] = "no-alcohol", ["startDate"] = today }));
        html = await PageAsync(client);
        Assert.Contains("Cette expérience n’est plus en cours.", html);
        Assert.Contains("Arrêter l’expérience", html);

        var stopped = await client.PostAsync("/Experiments/Stop", Form(html, new() { ["key"] = "no-screens", ["startDate"] = today }));
        Assert.Equal(HttpStatusCode.Redirect, stopped.StatusCode);
        Assert.Equal("/Dashboard#st-exp", stopped.Headers.Location!.ToString());

        html = await PageAsync(client);
        Assert.Contains("Expérience arrêtée.", html);
        Assert.Contains("Arrêtée le", html);
        Assert.Equal(4, StartButtons().Matches(html).Count);
    }

    [Fact]
    public async Task Sans_nuit_la_carte_n_apparait_qu_avec_une_experience()
    {
        var (client, _) = await SignedInAsync(role: null);
        var html = await PageAsync(client);
        Assert.Contains("st-empty", html);
        Assert.DoesNotContain("id=\"st-exp\"", html);

        // Expérience lancée, puis toutes les nuits supprimées : la carte reste pour pouvoir l'arrêter
        await client.PostAsync("/Experiments/Start", Form(html, new() { ["key"] = "no-alcohol" }));
        html = await PageAsync(client);
        Assert.Contains("st-empty", html);
        Assert.Contains("id=\"st-exp\"", html);
        Assert.Contains("Arrêter l’expérience", html);
    }

    [Fact]
    public async Task L_api_suit_les_memes_regles()
    {
        var userId = await CreateUserAsync(role: null);
        using var api = factory.ClientFor(userId);

        var initial = await Json(await api.GetAsync("/api/experiments"));
        Assert.Equal(JsonValueKind.Null, initial.GetProperty("current").ValueKind);
        Assert.Equal(4, initial.GetProperty("catalog").GetArrayLength());

        var unknown = await api.PostAsJsonAsync("/api/experiments", new { key = "inconnue" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("unknown_experiment", (await Json(unknown)).GetProperty("codes").GetProperty("key")[0].GetString());

        var started = await api.PostAsJsonAsync("/api/experiments", new { key = "no-alcohol" });
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var current = (await Json(started)).GetProperty("current");
        Assert.Equal(("no-alcohol", "InProgress"), (current.GetProperty("key").GetString(), current.GetProperty("status").GetString()));

        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsJsonAsync("/api/experiments", new { key = "no-screens" })).StatusCode);

        var startDate = current.GetProperty("startDate").GetString();
        Assert.Equal(HttpStatusCode.NotFound,
            (await api.PostAsJsonAsync("/api/experiments/current/stop", new { key = "no-screens", startDate })).StatusCode);
        var stopped = await api.PostAsJsonAsync("/api/experiments/current/stop", new { key = "no-alcohol", startDate });
        Assert.Equal(HttpStatusCode.OK, stopped.StatusCode);
        Assert.Equal("Stopped", (await Json(stopped)).GetProperty("current").GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound,
            (await api.PostAsJsonAsync("/api/experiments/current/stop", new { key = "no-alcohol", startDate })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.ClientFor(null).GetAsync("/api/experiments")).StatusCode);
    }

    [Fact]
    public async Task Un_compte_administratif_n_a_pas_acces_aux_experiences()
    {
        var (client, _) = await SignedInAsync(role: "SuperAdmin");
        var start = await client.PostAsync("/Experiments/Start",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["key"] = "no-screens" }));
        Assert.Equal(HttpStatusCode.Forbidden, start.StatusCode);

        var adminId = await CreateUserAsync(role: "SuperAdmin");
        using var api = factory.ClientFor(adminId);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync("/api/experiments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync("/api/experiments", new { key = "no-screens" })).StatusCode);
    }

    // Texte décodé (Razor encode les lettres accentuées) ; les jetons antiforgery restent lisibles
    private static async Task<string> PageAsync(HttpClient client) =>
        WebUtility.HtmlDecode(await client.GetStringAsync("/Dashboard"));

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task AddNightAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = db.Users.Single(u => u.Email == email);
        db.SleepEntries.Add(new SleepEntry
        {
            UserId = user.Id, Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), Bedtime = new TimeOnly(22, 30),
            WakeTime = new TimeOnly(7, 0), SleepOnsetMinutes = 15, Awakenings = 1, QualityRating = 8, RefreshmentRating = 7
        });
        await db.SaveChangesAsync();
    }

    private async Task<string> CreateUserAsync(string? role, string? email = null)
    {
        _ = factory.Server;
        email ??= $"experiences-{Guid.NewGuid():N}@test.local";
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
            Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        // Depuis !77 (séparation des espaces), un compte usager porte le rôle « User » (un admin pur n'a que son rôle admin)
        var effectiveRole = role ?? "User";
        if (!await roles.RoleExistsAsync(effectiveRole)) await roles.CreateAsync(new IdentityRole(effectiveRole));
        Assert.True((await users.AddToRoleAsync(user, effectiveRole)).Succeeded);
        return user.Id;
    }

    private async Task<(HttpClient Client, string Email)> SignedInAsync(string? role)
    {
        var email = $"experiences-{Guid.NewGuid():N}@test.local";
        await CreateUserAsync(role, email);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var login = await client.GetStringAsync("/Identity/Account/Login");
        var response = await client.PostAsync("/Identity/Account/Login", Form(login, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (client, email);
    }

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("class=\"btn btn-st-ghost st-exp__start\"")]
    private static partial Regex StartButtons();
}
