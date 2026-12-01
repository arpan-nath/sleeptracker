// Saisie express (« comme hier », #52) par de vraies requêtes HTTP : carte « Comme hier ? » de /Tracking, formulaire
// prérempli (?express=true), enregistrement en un clic (POST /Tracking/SaveLikeYesterday) et
// POST /api/sleep-entries/like-yesterday pour le client React.
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class ExpressEntryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";

    // ---------- Pages Razor ----------

    [Fact]
    public async Task La_carte_propose_la_nuit_de_la_veille_puis_disparait_une_fois_la_nuit_enregistree()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-1), notes: "note-de-la-veille");

        var page = await PageAsync(client, "/Tracking");
        Assert.Contains("Comme hier ?", page);
        Assert.Contains("action=\"/Tracking/SaveLikeYesterday\"", page);

        var saved = await client.PostAsync("/Tracking/SaveLikeYesterday", Form(page, new() { ["date"] = Iso(today) }));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var after = await PageAsync(client, "/Tracking");
        Assert.Contains("Nuit enregistrée avec les valeurs d’hier.", after);
        Assert.DoesNotContain("Comme hier ?", after);
        await using var db = factory.NewDb();
        var night = await db.SleepEntries.SingleAsync(e => e.UserId == userId && e.Date == today);
        Assert.Equal((new TimeOnly(23, 40), 25, 6), (night.Bedtime, night.SleepOnsetMinutes, night.QualityRating));
        Assert.Null(night.Notes);
    }

    [Fact]
    public async Task Ajuster_avant_d_enregistrer_preremplit_le_formulaire_sans_les_notes()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-1), notes: "note-de-la-veille");

        var page = await PageAsync(client, "/Tracking?express=true");

        Assert.Contains("Prérempli avec les valeurs de la nuit du", page);
        Assert.Contains($"value=\"{Iso(today)}\"", page);
        Assert.Contains("value=\"23:40\"", page);
        Assert.Matches(CheckedQuality6(), page);
        // Note de la veille visible dans l'historique, mais pas reprise dans le champ des notes
        Assert.Matches(EmptyNotes(), page);
        // Nouvelle nuit : pas d'identifiant, la carte « Comme hier ? » est remplacée par le rappel
        Assert.DoesNotContain("Comme hier ?", page);
        Assert.Matches(EmptyId(), page);
    }

    [Fact]
    public async Task Sans_nuit_la_veille_la_page_le_dit_et_le_clic_ne_cree_rien()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-3));

        var page = await PageAsync(client, "/Tracking");
        Assert.Contains("Aucune nuit n’est enregistrée pour hier", page);
        Assert.DoesNotContain("Comme hier ?", page);

        var prefill = await client.GetAsync("/Tracking?express=true");
        Assert.Equal(HttpStatusCode.Redirect, prefill.StatusCode);
        var post = await client.PostAsync("/Tracking/SaveLikeYesterday", Form(page, new() { ["date"] = Iso(today) }));
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        await using var db = factory.NewDb();
        Assert.False(await db.SleepEntries.AnyAsync(e => e.UserId == userId && e.Date == today));
    }

    [Fact]
    public async Task Un_clic_sur_une_date_deja_saisie_rouvre_le_formulaire_avec_l_erreur()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-2));
        await AddNightAsync(userId, today.AddDays(-1), notes: "deja-saisie");
        var page = await PageAsync(client, "/Tracking");

        // Envoi d'une page restée ouverte : la nuit d'hier existe déjà
        var response = await client.PostAsync("/Tracking/SaveLikeYesterday", Form(page, new() { ["date"] = Iso(today.AddDays(-1)) }));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Une nuit est déjà enregistrée pour cette date.", html);
        Assert.Contains("Prérempli avec les valeurs de la nuit du", html);
        await using var db = factory.NewDb();
        Assert.Equal("deja-saisie", (await db.SleepEntries.SingleAsync(e => e.UserId == userId && e.Date == today.AddDays(-1))).Notes);
    }

    [Fact]
    public async Task Une_date_illisible_est_refusee_sans_enregistrer_la_nuit_du_jour()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-1));
        var page = await PageAsync(client, "/Tracking");

        var response = await client.PostAsync("/Tracking/SaveLikeYesterday", Form(page, new() { ["date"] = "pas-une-date" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = factory.NewDb();
        Assert.False(await db.SleepEntries.AnyAsync(e => e.UserId == userId && e.Date == today));
    }

    [Fact]
    public async Task Api_like_yesterday_donne_la_vraie_raison_quand_il_n_y_a_pas_de_veille()
    {
        var api = factory.ClientFor(ApiFactory.UserB);
        var recorded = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-400);
        await AddNightAsync(ApiFactory.UserB, recorded);

        var future = await api.PostAsJsonAsync("/api/sleep-entries/like-yesterday",
            new { date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3) });
        var duplicate = await api.PostAsJsonAsync("/api/sleep-entries/like-yesterday", new { date = recorded });
        var minValue = await api.PostAsJsonAsync("/api/sleep-entries/like-yesterday", new { date = DateOnly.MinValue });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, future.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, minValue.StatusCode);
    }

    // ---------- API (client React) ----------

    [Fact]
    public async Task Api_like_yesterday_cree_la_nuit_puis_refuse_un_doublon_et_l_absence_de_veille()
    {
        var api = factory.ClientFor(ApiFactory.UserA);
        // Dates passées et propres à ce test : l'API reçoit la date de la nuit à enregistrer
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-200);
        await AddNightAsync(ApiFactory.UserA, date.AddDays(-1), notes: "note-api");

        var created = await api.PostAsJsonAsync("/api/sleep-entries/like-yesterday", new { date });
        var duplicate = await api.PostAsJsonAsync("/api/sleep-entries/like-yesterday", new { date });
        var noPrevious = await api.PostAsJsonAsync("/api/sleep-entries/like-yesterday", new { date = date.AddDays(-50) });
        var missingDate = await api.PostAsJsonAsync("/api/sleep-entries/like-yesterday", new { });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var entry = (await created.Content.ReadFromJsonAsync<SleepEntryDto>())!;
        Assert.Equal((date, new TimeOnly(23, 40), 3, (string?)null), (entry.Date, entry.Bedtime, entry.Awakenings, entry.Notes));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noPrevious.StatusCode);
        Assert.StartsWith("Aucune nuit n’est enregistrée pour hier", (await noPrevious.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.BadRequest, missingDate.StatusCode);
    }

    [Fact]
    public async Task Api_like_yesterday_ne_reprend_jamais_la_nuit_d_un_autre_utilisateur()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-300);
        await AddNightAsync(ApiFactory.UserB, date.AddDays(-1));

        var response = await factory.ClientFor(ApiFactory.UserA).PostAsJsonAsync("/api/sleep-entries/like-yesterday", new { date });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var db = factory.NewDb();
        Assert.False(await db.SleepEntries.AnyAsync(e => e.UserId == ApiFactory.UserA && e.Date == date));
    }

    // ---------- Outils ----------

    /// <summary>Page Razor décodée : les accents y sont encodés en entités HTML.</summary>
    private static async Task<string> PageAsync(HttpClient client, string url) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(url));

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    /// <summary>« Aujourd'hui » de l'utilisateur, calculé comme par l'app (son fuseau).</summary>
    private async Task<DateOnly> TodayAsync(string userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUserClock>().GetTodayAsync(userId);
    }

    private async Task AddNightAsync(string userId, DateOnly date, string? notes = null)
    {
        await using var db = factory.NewDb();
        db.SleepEntries.Add(new SleepEntry
        {
            UserId = userId, Date = date, Bedtime = new(23, 40), WakeTime = new(6, 50), SleepOnsetMinutes = 25,
            Awakenings = 3, QualityRating = 6, RefreshmentRating = 5, Notes = notes, CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    /// <summary>Compte créé directement, puis connecté par la vraie page de connexion (cookie conservé).</summary>
    private async Task<(HttpClient Client, string UserId)> SignedInAsync()
    {
        _ = factory.Server;
        var email = $"express-{Guid.NewGuid():N}@test.local";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            userId = user.Id;
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await PageAsync(client, "/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, userId);
    }

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("id=\"st-quality-6\" checked=\"checked\"")]
    private static partial Regex CheckedQuality6();

    [GeneratedRegex("<textarea[^>]*name=\"Form.Notes\"[^>]*>\\s*</textarea>")]
    private static partial Regex EmptyNotes();

    [GeneratedRegex("name=\"Form.Id\" value=\"\"")]
    private static partial Regex EmptyId();
}
