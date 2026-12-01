// Tests d'intégration de /api : codes HTTP (201, 204, 400, 401, 404, 409, 415, 422), messages localisés,
// filtrage par utilisateur et document OpenAPI. Chaque test utilise ses propres dates (base partagée par la classe).
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using sleeptracker.DTOs.Dashboard;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Sleep;

namespace sleeptracker.Tests.Api;

public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Sleep = "/api/sleep-entries";
    private const string Habits = "/api/habit-entries";

    // Hier (UTC) moins quelques jours : toujours dans le passé, quel que soit le fuseau du test.
    private static DateOnly Day(int daysAgo) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1 - daysAgo);

    private static object Night(DateOnly date, int sleepOnsetMinutes = 15, int quality = 7) => new
    {
        date, bedtime = "23:00:00", wakeTime = "07:00:00", sleepOnsetMinutes, awakenings = 1,
        qualityRating = quality, refreshmentRating = 6, notes = "test"
    };

    private static object HabitDay(DateOnly date, int stressLevel = 3) => new
    {
        date, caffeineLastTime = "10:00:00", alcoholDrinks = 0, screenMinutesBeforeBed = 30,
        exerciseMinutes = 20, stressLevel, napMinutes = 0
    };

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Sans_connexion_l_api_repond_401_en_ProblemDetails_et_non_une_redirection()
    {
        var response = await factory.ClientFor(null).GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(401, (await Json(response)).GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Sans_connexion_les_pages_Razor_redirigent_toujours_vers_la_connexion()
    {
        var response = await factory.ClientFor(null).GetAsync("/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Identity/Account/Login", response.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task Creer_puis_lire_une_nuit()
    {
        var client = factory.ClientFor(ApiFactory.UserA);

        var created = await client.PostAsJsonAsync(Sleep, Night(Day(0)));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var entry = await created.Content.ReadFromJsonAsync<SleepEntryDto>();
        Assert.NotNull(entry);
        Assert.Equal(Day(0), entry.Date);
        Assert.Equal(8 * 60 - 15 - 5, entry.ActualSleepMinutes); // 1 réveil × 5 min (barème v0)
        Assert.Equal($"{Sleep}/{entry.Id}", created.Headers.Location?.AbsolutePath);

        var read = await client.GetFromJsonAsync<SleepEntryDto>($"{Sleep}/{entry.Id}");
        Assert.Equal(entry.Id, read!.Id);
    }

    [Fact]
    public async Task Deux_nuits_a_la_meme_date_donnent_409()
    {
        var client = factory.ClientFor(ApiFactory.UserA);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Sleep, Night(Day(1)))).StatusCode);

        var response = await client.PostAsJsonAsync(Sleep, Night(Day(1)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("Une nuit est déjà enregistrée", (await Json(response)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Duree_impossible_donne_422_avec_le_champ_et_le_code()
    {
        var client = factory.ClientFor(ApiFactory.UserA);

        // 30 min au lit et 60 min pour s'endormir : aucune minute de sommeil
        var response = await client.PostAsJsonAsync(Sleep, new
        {
            date = Day(2), bedtime = "23:00:00", wakeTime = "23:30:00", sleepOnsetMinutes = 60, awakenings = 0,
            qualityRating = 5, refreshmentRating = 5
        });

        Assert.Equal((HttpStatusCode)422, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await Json(response);
        Assert.Equal(422, body.GetProperty("status").GetInt32());
        Assert.True(body.TryGetProperty("traceId", out _));
        Assert.Equal("invalid_duration", body.GetProperty("codes").GetProperty("sleepOnsetMinutes")[0].GetString());
        Assert.NotEmpty(body.GetProperty("errors").GetProperty("sleepOnsetMinutes")[0].GetString()!);
    }

    [Fact]
    public async Task Date_future_donne_422_avec_un_message_localise()
    {
        var future = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);

        var fr = await factory.ClientFor(ApiFactory.UserA, "fr").PostAsJsonAsync(Sleep, Night(future));
        var en = await factory.ClientFor(ApiFactory.UserA, "en").PostAsJsonAsync(Sleep, Night(future));

        Assert.Equal((HttpStatusCode)422, fr.StatusCode);
        var frBody = await Json(fr);
        Assert.Equal("future_date", frBody.GetProperty("codes").GetProperty("date")[0].GetString());
        Assert.Equal("The date cannot be in the future.", (await Json(en)).GetProperty("errors").GetProperty("date")[0].GetString());
        Assert.NotEqual("The date cannot be in the future.", frBody.GetProperty("errors").GetProperty("date")[0].GetString());
    }

    [Fact]
    public async Task Champ_obligatoire_absent_donne_400()
    {
        var response = await factory.ClientFor(ApiFactory.UserA).PostAsJsonAsync(Sleep, new { date = Day(3) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var errors = (await Json(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("bedtime", out var bedtime));
        Assert.Equal("Une valeur est requise.", bedtime[0].GetString());
    }

    [Fact]
    public async Task Valeur_illisible_donne_400_sur_le_champ_concerne()
    {
        var response = await factory.ClientFor(ApiFactory.UserA).PostAsync(Sleep,
            new StringContent("""{"date":"pas une date"}""", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("date", out _));
    }

    [Fact]
    public async Task Corps_non_JSON_donne_415()
    {
        var response = await factory.ClientFor(ApiFactory.UserA).PostAsync(Sleep,
            new StringContent("date=2026-01-01", Encoding.UTF8, "application/x-www-form-urlencoded"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Les_nuits_d_un_autre_utilisateur_sont_introuvables()
    {
        var owner = factory.ClientFor(ApiFactory.UserA);
        var other = factory.ClientFor(ApiFactory.UserB);
        var entry = await (await owner.PostAsJsonAsync(Sleep, Night(Day(4)))).Content.ReadFromJsonAsync<SleepEntryDto>();

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Sleep}/{entry!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"{Sleep}/{entry.Id}", Night(Day(4), quality: 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Sleep}/{entry.Id}")).StatusCode);
        Assert.DoesNotContain(await other.GetFromJsonAsync<List<SleepEntryDto>>(Sleep) ?? [], e => e.Id == entry.Id);

        // La nuit est intacte pour son propriétaire
        Assert.Equal(7, (await owner.GetFromJsonAsync<SleepEntryDto>($"{Sleep}/{entry.Id}"))!.QualityRating);
    }

    [Fact]
    public async Task Modifier_puis_supprimer_une_nuit()
    {
        var client = factory.ClientFor(ApiFactory.UserA);
        var entry = await (await client.PostAsJsonAsync(Sleep, Night(Day(5)))).Content.ReadFromJsonAsync<SleepEntryDto>();

        var updated = await client.PutAsJsonAsync($"{Sleep}/{entry!.Id}", Night(Day(5), quality: 9));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(9, (await updated.Content.ReadFromJsonAsync<SleepEntryDto>())!.QualityRating);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Sleep}/{entry.Id}")).StatusCode);
        var gone = await client.GetAsync($"{Sleep}/{entry.Id}");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal("application/problem+json", gone.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Apercu_de_la_duree()
    {
        var client = factory.ClientFor(ApiFactory.UserA);

        var ok = await client.GetFromJsonAsync<SleepDurationDto>(
            $"{Sleep}/duration?bedtime=23:00&wakeTime=07:00&sleepOnsetMinutes=20&awakenings=2");
        var invalid = await client.GetAsync($"{Sleep}/duration?bedtime=23:00&wakeTime=07:00&awakenings=99");

        Assert.Equal(480, ok!.TimeInBedMinutes);
        Assert.Equal(480 - 20 - 10, ok.ActualSleepMinutes);
        Assert.Equal(480 - 20 - 10 - 480, ok.GapMinutes);
        Assert.Equal((HttpStatusCode)422, invalid.StatusCode);
        Assert.Equal("out_of_range", (await Json(invalid)).GetProperty("codes").GetProperty("awakenings")[0].GetString());
    }

    [Fact]
    public async Task Habitudes_201_409_et_422()
    {
        var client = factory.ClientFor(ApiFactory.UserA);

        var created = await client.PostAsJsonAsync(Habits, HabitDay(Day(6)));
        var duplicate = await client.PostAsJsonAsync(Habits, HabitDay(Day(6)));
        var invalid = await client.PostAsJsonAsync(Habits, HabitDay(Day(7), stressLevel: 11));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var entry = await created.Content.ReadFromJsonAsync<HabitEntryDto>();
        Assert.Equal(new TimeOnly(10, 0), entry!.CaffeineLastTime);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal((HttpStatusCode)422, invalid.StatusCode);
        Assert.Equal("out_of_range", (await Json(invalid)).GetProperty("codes").GetProperty("stressLevel")[0].GetString());
    }

    [Fact]
    public async Task Les_habitudes_d_un_autre_utilisateur_sont_introuvables()
    {
        var entry = await (await factory.ClientFor(ApiFactory.UserA).PostAsJsonAsync(Habits, HabitDay(Day(8))))
            .Content.ReadFromJsonAsync<HabitEntryDto>();
        var other = factory.ClientFor(ApiFactory.UserB);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Habits}/{entry!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Habits}/{entry.Id}")).StatusCode);
    }

    [Fact]
    public async Task Tableau_de_bord_de_l_utilisateur_connecte()
    {
        var client = factory.ClientFor(ApiFactory.UserB);
        await client.PostAsJsonAsync(Sleep, Night(Day(9)));

        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/dashboard?period=30");
        var fallback = await client.GetFromJsonAsync<DashboardDto>("/api/dashboard?period=12");

        Assert.Equal(30, dashboard!.Period);
        Assert.Contains(dashboard.RecentNights, n => n.Date == Day(9));
        Assert.Equal(7, fallback!.Period);
        // Série et défis de régularité (#53) exposés au client React
        Assert.True(dashboard.Streak.Best >= 1);
        Assert.Equal(["bedtime", "wake", "weekend"], dashboard.Challenges.Items.Select(i => i.Key));
    }

    [Fact]
    public async Task Le_document_OpenAPI_decrit_les_endpoints_et_leurs_codes()
    {
        var doc = await Json(await factory.ClientFor(null).GetAsync("/openapi/v1.json"));
        var paths = doc.GetProperty("paths");

        Assert.True(paths.TryGetProperty("/api/dashboard", out _));
        Assert.True(paths.TryGetProperty("/api/habit-entries/{id}", out _));
        Assert.False(paths.TryGetProperty("/Admin/Scores/Recalculate/{userId}", out _));
        var post = paths.GetProperty("/api/sleep-entries").GetProperty("post").GetProperty("responses");
        foreach (var code in new[] { "201", "400", "401", "409", "422" })
            Assert.True(post.TryGetProperty(code, out _), $"Code {code} absent de POST /api/sleep-entries");
    }
}
