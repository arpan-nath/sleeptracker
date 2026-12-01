// Saisie en langage naturel (#58), par de vraies requêtes HTTP (environnement Testing : lecture de démonstration).
// La phrase préremplit le formulaire ; aucune nuit n'est enregistrée avant l'enregistrement normal.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Integration;

namespace sleeptracker.Tests.NaturalEntry;

[Collection(SequentialCollection.Name)]
public sealed partial class NaturalEntryHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";
    private const string Sentence = "Couché à 23 h 30, levé à 7 h, endormi en 20 min, réveillé deux fois, qualité 7, reposé 6.";

    [Fact]
    public async Task Razor_preremplit_le_formulaire_sans_rien_enregistrer()
    {
        var (client, userId) = await SignedInAsync();
        var page = await client.GetStringAsync("/Tracking");
        Assert.Contains("data-st-natural-form", page);

        var response = await client.PostAsync("/Tracking/Parse", Form(page, new()
        {
            ["sentence"] = Sentence, ["notes"] = "Ma note gardée"
        }));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-st-natural-notice", html);
        Assert.Contains("Proposition de démonstration, sans IA.", html);
        Assert.Contains("value=\"23:30\"", html);
        Assert.Contains("value=\"07:00\"", html);
        Assert.Matches("name=\"Form.SleepOnsetMinutes\"[^>]*value=\"20\"|value=\"20\"[^>]*name=\"Form.SleepOnsetMinutes\"", html);
        Assert.Matches("id=\"st-quality-7\"[^>]*checked|checked[^>]*id=\"st-quality-7\"", html);
        Assert.Contains("Ma note gardée</textarea>", html);
        await using var db = factory.NewDb();
        Assert.False(await db.SleepEntries.AnyAsync(e => e.UserId == userId));
    }

    [Fact]
    public async Task Razor_champs_non_compris_laisses_vides_et_listes()
    {
        var (client, _) = await SignedInAsync();
        var page = await client.GetStringAsync("/Tracking");

        var html = WebUtility.HtmlDecode(await (await client.PostAsync("/Tracking/Parse", Form(page, new() { ["sentence"] = "Couché à minuit." })))
            .Content.ReadAsStringAsync());

        Assert.Contains("value=\"00:00\"", html);
        Assert.DoesNotContain("value=\"07:00\"", html);   // pas de valeur par défaut présentée comme comprise
        Assert.Contains("Champs à compléter : Lever, Temps d’endormissement (min), Nombre de réveils, Qualité du sommeil, Sensation au réveil.", html);
    }

    [Theory]
    [InlineData("", HttpStatusCode.BadRequest, "Écrivez une phrase qui décrit votre nuit.")]
    [InlineData("J'ai bien dormi.", HttpStatusCode.OK, "Aucune valeur n’a pu être lue dans cette phrase.")]
    public async Task Razor_phrase_refusee_avec_message_lie_au_champ(string sentence, HttpStatusCode status, string message)
    {
        var (client, _) = await SignedInAsync();
        var page = await client.GetStringAsync("/Tracking");

        var response = await client.PostAsync("/Tracking/Parse", Form(page, new() { ["sentence"] = sentence }));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(status, response.StatusCode);
        Assert.Contains(message, html);
        Assert.Contains("aria-describedby=\"st-natural-help st-natural-error\"", html);
        Assert.DoesNotContain("data-st-natural-notice", html);
    }

    [Fact]
    public async Task Razor_sans_jeton_antiforgery_refuse()
    {
        var (client, _) = await SignedInAsync();
        var response = await client.PostAsync("/Tracking/Parse", new FormUrlEncodedContent(new Dictionary<string, string> { ["sentence"] = Sentence }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Razor_zone_absente_en_modification()
    {
        var (client, userId) = await SignedInAsync();
        await using (var db = factory.NewDb())
        {
            db.SleepEntries.Add(new SleepEntry
            {
                UserId = userId, Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2), Bedtime = new(23, 0), WakeTime = new(7, 0),
                SleepOnsetMinutes = 10, Awakenings = 0, QualityRating = 7, RefreshmentRating = 7, CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        await using var check = factory.NewDb();
        var id = await check.SleepEntries.Where(e => e.UserId == userId).Select(e => e.Id).SingleAsync();
        Assert.DoesNotContain("data-st-natural-form", await client.GetStringAsync($"/Tracking?edit={id}"));
    }

    [Fact]
    public async Task Api_renvoie_une_proposition_sans_rien_enregistrer()
    {
        var client = factory.ClientFor(ApiFactory.UserA);
        var status = await client.GetFromJsonAsync<JsonElement>("/api/natural-entry");
        Assert.True(status.GetProperty("available").GetBoolean());
        Assert.Equal(300, status.GetProperty("maxLength").GetInt32());
        await using var before = factory.NewDb();
        var count = await before.SleepEntries.CountAsync(e => e.UserId == ApiFactory.UserA);

        var response = await client.PostAsJsonAsync("/api/natural-entry", new { sentence = Sentence });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var draft = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("23:30:00", draft.GetProperty("bedtime").GetString());
        Assert.Equal("07:00:00", draft.GetProperty("wakeTime").GetString());
        Assert.Equal(2, draft.GetProperty("awakenings").GetInt32());
        Assert.Equal(6, draft.GetProperty("refreshmentRating").GetInt32());
        Assert.True(draft.GetProperty("isDemo").GetBoolean());
        Assert.False(draft.TryGetProperty("notes", out _));
        await using var after = factory.NewDb();
        Assert.Equal(count, await after.SleepEntries.CountAsync(e => e.UserId == ApiFactory.UserA));
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("Bonne nuit.", "nothing_found")]
    public async Task Api_phrase_refusee_en_422_avec_code(string sentence, string code)
    {
        var response = await factory.ClientFor(ApiFactory.UserB, "en").PostAsJsonAsync("/api/natural-entry", new { sentence });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("codes").GetProperty("sentence")[0].GetString());
    }

    [Fact]
    public async Task Api_phrase_trop_longue_refusee()
    {
        var response = await factory.ClientFor(ApiFactory.UserB).PostAsJsonAsync("/api/natural-entry", new { sentence = new string('a', 301) });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("too_long", problem.GetProperty("codes").GetProperty("sentence")[0].GetString());
    }

    [Fact]
    public async Task Api_anonyme_refuse()
    {
        var response = await factory.ClientFor(null).PostAsJsonAsync("/api/natural-entry", new { sentence = Sentence });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Outils (comme CriticalFlowsTests) ----------

    private async Task<(HttpClient Client, string UserId)> SignedInAsync()
    {
        _ = factory.Server;
        var email = $"phrase-{Guid.NewGuid():N}@test.local";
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
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var page = await client.GetStringAsync("/Identity/Account/Login");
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

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
