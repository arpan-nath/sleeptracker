// /api/reports pour l'écran React (issue #86) : mêmes règles que l'ancienne page « Mes rapports » — période proposée
// (7 jours finissant à la dernière nuit), refus expliqués en 422 avec leur code, rapport ou PDF d'un autre utilisateur
// introuvable (404), jeton obligatoire. Double clic, absence de crédit et résumé hebdomadaire : CriticalFlowsTests.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

public sealed class ReportsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly Day(int daysAgo) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2 - daysAgo);

    private async Task<string> UserWithNightsAsync(int credits = 0, params int[] daysAgo)
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        await using var db = factory.NewDb();
        foreach (var day in daysAgo)
            db.SleepEntries.Add(new SleepEntry
            {
                UserId = user.Id, Date = Day(day), Bedtime = new(23, 0), WakeTime = new(7, 0), SleepOnsetMinutes = 15,
                Awakenings = 1, QualityRating = 7, RefreshmentRating = 7, CreatedAt = DateTime.UtcNow
            });
        if (credits > 0)
            db.CreditTransactions.Add(new CreditTransaction { UserId = user.Id, Type = CreditTransactionType.FreeGrant,
                Amount = credits, Balance = credits, ReferenceId = "registration", CreatedAt = DateTime.UtcNow.AddDays(-1) });
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task<int> ReportOfAsync(string userId)
    {
        await using var db = factory.NewDb();
        var report = new Report { UserId = userId, DateRangeStart = Day(10), DateRangeEnd = Day(10), ScoresJson = "{}",
            RecommendationsJson = "{}", PdfPath = "report-inexistant.pdf", CreatedAt = DateTime.UtcNow };
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        return report.Id;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    [Fact]
    public async Task Periode_proposee_7_jours_finissant_a_la_derniere_nuit()
    {
        var userId = await UserWithNightsAsync(0, 3, 5);
        using var api = factory.ClientFor(userId);
        using var response = await api.GetAsync("/api/reports");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var page = await JsonAsync(response);
        Assert.Equal(Day(3).AddDays(-6).ToString("yyyy-MM-dd"), page.GetProperty("dateRangeStart").GetString());
        Assert.Equal(Day(3).ToString("yyyy-MM-dd"), page.GetProperty("dateRangeEnd").GetString());
    }

    [Fact]
    public async Task Rapport_d_un_autre_utilisateur_introuvable_sur_toutes_les_routes()
    {
        var bob = await UserWithNightsAsync();
        var bobReport = await ReportOfAsync(bob);
        var alice = await UserWithNightsAsync();
        using var api = factory.ClientFor(alice);

        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/reports?id={bobReport}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/reports/{bobReport}/status")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/reports/{bobReport}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/reports/{bobReport}/pdf/download")).StatusCode);
        using var email = await api.PostAsync($"/api/reports/{bobReport}/email", null);
        Assert.Equal(HttpStatusCode.NotFound, email.StatusCode);
        Assert.Equal("Ce rapport n’existe pas.", (await JsonAsync(email)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Courriel_sans_serveur_SMTP_indique_l_indisponibilite()
    {
        var userId = await UserWithNightsAsync();
        var report = await ReportOfAsync(userId);
        using var api = factory.ClientFor(userId);
        using var response = await api.PostAsync($"/api/reports/{report}/email", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("email-unavailable", (await JsonAsync(response)).GetProperty("status").GetString());
    }

    [Theory]
    [InlineData(0, true, "insufficient_credits")]
    [InlineData(3, false, "no_nights")]
    public async Task Demande_refusee_en_422_avec_son_code(int credits, bool withNights, string code)
    {
        var userId = withNights ? await UserWithNightsAsync(credits, 1) : await UserWithNightsAsync(credits);
        using var api = factory.ClientFor(userId);
        using var response = await api.PostAsJsonAsync("/api/reports", new { dateRangeStart = Day(1), dateRangeEnd = Day(1) });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await JsonAsync(response);
        Assert.Contains(code, problem.GetProperty("codes").GetProperty("").EnumerateArray().Select(c => c.GetString()));
        await using var db = factory.NewDb();
        Assert.False(db.Reports.Any(r => r.UserId == userId));
    }

    [Fact]
    public async Task Fin_de_periode_dans_le_futur_liee_a_son_champ()
    {
        var userId = await UserWithNightsAsync(3, 1);
        using var api = factory.ClientFor(userId);
        using var response = await api.PostAsJsonAsync("/api/reports",
            new { dateRangeStart = Day(1), dateRangeEnd = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5) });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await JsonAsync(response)).GetProperty("errors").TryGetProperty("dateRangeEnd", out _));
    }

    [Fact]
    public async Task Sans_jeton_refuse()
    {
        using var api = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/reports")).StatusCode);
    }
}
