using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Enums;
using sleeptracker.Services.Admin.Ai;
using sleeptracker.Tests.Admin;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

public sealed class AdminSummaryApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/summary";
    [Fact]
    public async Task Acces_et_absence_de_generation_a_la_lecture()
    {
        var member = await TestAccounts.CreateAsync(factory, "User");
        using var user = factory.ClientFor(member.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync(Url + "/pdf")).StatusCode);
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        var actor = await TestAccounts.CreateAsync(factory, "AdminMateriel");
        using var api = factory.ClientFor(actor.Id);
        var latest = await api.GetAsync(Url);
        Assert.Equal(HttpStatusCode.NoContent, latest.StatusCode);
        Assert.True(latest.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync(Url + "/defaults")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.PostAsJsonAsync(Url, new { from = "2026-01-01", to = "2026-01-31", period = 0 })).StatusCode);
    }
    [Fact]
    public async Task Selection_et_limitation_par_compte()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(actor.Id);
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await api.PostAsJsonAsync(Url, new { from = "2026-01-31", to = "2026-01-01" })).StatusCode);
        var limited = await api.PostAsJsonAsync(Url, new { });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Null(limited.Headers.Location);
        var other = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var second = factory.ClientFor(other.Id);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await second.PostAsJsonAsync(Url, new { from = "2026-01-01", to = "2026-01-31", comparisonMode = 2 })).StatusCode);
    }
    [Fact]
    public async Task Apercu_et_telechargement_lies_au_compte_langue_version_et_roles()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(actor.Id);
        var example = AdminReportPdfTests.Example;
        var report = example with { Data = example.Data with { Today = example.Data.Today! with {
            Date = DateOnly.FromDateTime(factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime) } } };
        factory.Services.GetRequiredService<AdminReportCache>().Save(actor.Id, "fr", ["SuperAdmin"], report);
        var path = Url + "/pdf?generatedAt=" + Uri.EscapeDataString(report.GeneratedAt.ToString("O"));
        var preview = await api.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal("application/pdf", preview.Content.Headers.ContentType?.MediaType);
        Assert.True(preview.Headers.CacheControl?.NoStore);
        using var db = factory.NewDb();
        Assert.False(await db.AuditLogs.AnyAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.DownloadAdminReport));
        var download = await api.GetAsync(path + "&download=true");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.DownloadAdminReport));
        // Changer de langue ne fait plus disparaître le rapport (#103) : même version, même compte.
        using var english = factory.ClientFor(actor.Id, "en");
        var translated = await english.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, translated.StatusCode);
        Assert.Equal("application/pdf", translated.Content.Headers.ContentType?.MediaType);
        var other = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var second = factory.ClientFor(other.Id);
        Assert.Equal(HttpStatusCode.Gone, (await second.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await api.GetAsync(Url + "/pdf?generatedAt=2000-01-01T00:00:00Z")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await api.GetAsync(Url + "?from=2000-01-01")).StatusCode);
        await TestAccounts.CreateAsync(factory, "AdminArticle");
        var extraRole = await db.Roles.SingleAsync(r => r.Name == "AdminArticle");
        db.UserRoles.Add(new() { UserId = actor.Id, RoleId = extraRole.Id }); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Gone, (await api.GetAsync(path + "&download=true")).StatusCode);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.DownloadAdminReport));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public async Task Rapport_reste_disponible_apres_un_changement_de_langue(string language)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        var example = AdminReportPdfTests.Example;
        var report = example with { Data = example.Data with { Today = example.Data.Today! with {
            Date = DateOnly.FromDateTime(factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime) } } };
        factory.Services.GetRequiredService<AdminReportCache>().Save(actor.Id, "fr", ["SuperAdmin"], report);
        using var api = factory.ClientFor(actor.Id, language);
        var response = await api.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(report.GeneratedAt, root.GetProperty("generatedAt").GetDateTime().ToUniversalTime());
        var data = root.GetProperty("data");
        Assert.Equal("2026-11-01", data.GetProperty("from").GetString());
        Assert.Equal("2026-11-30", data.GetProperty("to").GetString());
        Assert.Equal(218, data.GetProperty("sections")[0].GetProperty("currentState")[0].GetProperty("value").GetInt64());
        Assert.Equal(1203, data.GetProperty("sections")[1].GetProperty("currentState")[1].GetProperty("value").GetInt64());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("report").GetProperty("overview").GetString()));
        var pdf = await api.GetAsync(Url + "/pdf?generatedAt=" + Uri.EscapeDataString(report.GeneratedAt.ToString("O")));
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        // Le rapport français reste servi tel quel.
        using var french = factory.ClientFor(actor.Id, "fr");
        Assert.Equal(HttpStatusCode.OK, (await french.GetAsync(Url)).StatusCode);
    }
}
