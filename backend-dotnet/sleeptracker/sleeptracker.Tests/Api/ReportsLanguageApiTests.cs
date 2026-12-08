// /api/reports et langue (issue #104) : l'écran React n'envoie pas le cookie de culture, il transmet la langue par
// l'en-tête Accept-Language. Un rapport généré en français doit être lu et téléchargé dans la langue demandée.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.DTOs.Reports;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Tests.Integration;
using sleeptracker.Tests.Reports;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

[Collection(SequentialCollection.Name)]
public sealed class ReportsLanguageApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly Day(int daysAgo) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2 - daysAgo);

    [Fact]
    public async Task Un_rapport_genere_en_francais_est_servi_a_React_dans_la_langue_d_Accept_Language()
    {
        // Environnement Testing : texte de démonstration (DemoAiReportWriter)
        var user = await TestAccounts.CreateAsync(factory, "User");
        await using (var db = factory.NewDb())
        {
            for (var day = 0; day < 3; day++)
                db.SleepEntries.Add(new SleepEntry
                {
                    UserId = user.Id, Date = Day(day), Bedtime = new(23, 0), WakeTime = new(7, 0), SleepOnsetMinutes = 15,
                    Awakenings = 1, QualityRating = 7, RefreshmentRating = 7, CreatedAt = DateTime.UtcNow
                });
            db.CreditTransactions.Add(new CreditTransaction { UserId = user.Id, Type = CreditTransactionType.FreeGrant,
                Amount = 10, Balance = 10, ReferenceId = "registration", CreatedAt = DateTime.UtcNow.AddDays(-1) });
            await db.SaveChangesAsync();
        }

        using var fr = factory.ClientFor(user.Id, "fr");
        using var created = await fr.PostAsJsonAsync("/api/reports", new { dateRangeStart = Day(2), dateRangeEnd = Day(0) });
        Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
        var report = await WaitForReportAsync(user.Id);
        var scores = JsonSerializer.Deserialize<ReportScoresDto>(report.ScoresJson, ReportJson.Options)!;

        using var es = factory.ClientFor(user.Id, "es");
        using var page = await es.GetAsync($"/api/reports?id={report.Id}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        using var json = JsonDocument.Parse(await page.Content.ReadAsStringAsync());
        var summary = json.RootElement.GetProperty("page").GetProperty("selected")
            .GetProperty("recommendations").GetProperty("summary").GetString();

        using var en = factory.ClientFor(user.Id, "en");
        using var pdf = await en.GetAsync($"/api/reports/{report.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        var text = ReportLanguageTests.PdfText(await pdf.Content.ReadAsByteArrayAsync());

        await using (var check = factory.NewDb())
            Assert.Single(await check.CreditTransactions.Where(t => t.UserId == user.Id && t.Type == CreditTransactionType.Spend).ToListAsync());
        Assert.Equal((await DemoTextAsync("es", scores)).Summary, summary);
        Assert.DoesNotContain(ReportLanguageTests.Compact("Résumé et recommandations"), text);
        Assert.Contains(ReportLanguageTests.Compact("Summary and recommendations"), text);
        Assert.Contains(ReportLanguageTests.Compact((await DemoTextAsync("en", scores)).Summary), text);
    }

    private static async Task<ReportRecommendationsDto> DemoTextAsync(string culture, ReportScoresDto scores)
    {
        using (CultureScope.Use(culture))
            return await new DemoAiReportWriter(ReportServiceTests.Localizer(), NullLogger<DemoAiReportWriter>.Instance).WriteAsync(scores);
    }

    private async Task<Report> WaitForReportAsync(string userId)
    {
        for (var i = 0; i < 100; i++)
        {
            await using var db = factory.NewDb();
            var report = await db.Reports.AsNoTracking().SingleOrDefaultAsync(r => r.UserId == userId);
            if (report?.PdfPath is not null) return report;
            await Task.Delay(100);
        }
        Assert.Fail("Le rapport n'a pas été généré à temps.");
        return null!;
    }
}
