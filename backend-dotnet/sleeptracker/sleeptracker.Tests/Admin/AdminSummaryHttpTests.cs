using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Services.Admin.Ai;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;
namespace sleeptracker.Tests.Admin;

public sealed class AdminSummaryHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Lecture_du_dernier_rapport_sans_cache_http_et_sans_generation()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        var response=await client.GetAsync("/Admin/LatestSummary");
        Assert.Equal(HttpStatusCode.NoContent,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/Admin/LatestSummary?from=invalide")).StatusCode);
    }
    [Fact]
    public async Task Antiforgery_selection_et_indisponibilite_protegent_le_point_entree()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsync("/Admin/Summary",new FormUrlEncodedContent([]))).StatusCode);
        var html=await client.GetStringAsync("/Admin");
        Assert.Contains("data-st-ai-form",html);
        var response=await client.PostAsync("/Admin/Summary",AdminListContextTests.Fields(html,("from","2026-01-01"),("to","2026-01-31"),("period","Day")));
        Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.DoesNotContain("Exception",await response.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task Limite_par_compte_et_pas_de_redirection_mot_de_passe()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        var html=await client.GetStringAsync("/Admin");
        for(var i=0;i<2;i++) Assert.Equal(HttpStatusCode.UnprocessableEntity,(await client.PostAsync("/Admin/Summary",
            AdminListContextTests.Fields(html,("from","invalide"),("to","2026-01-01")))).StatusCode);
        var limited=await client.PostAsync("/Admin/Summary",AdminListContextTests.Fields(html));
        Assert.Equal(HttpStatusCode.TooManyRequests,limited.StatusCode);
        Assert.Null(limited.Headers.Location);
        var other=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var second=await TestAccounts.LoginAsync(factory,other);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,(await second.PostAsync("/Admin/Summary",
            AdminListContextTests.Fields(await second.GetStringAsync("/Admin")))).StatusCode);
    }
    [Fact]
    public async Task Materiel_peut_demander_un_bilan_de_catalogue()
    {
        var actor=await TestAccounts.CreateAsync(factory,"AdminMateriel");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        var html=await client.GetStringAsync("/Admin");
        Assert.Contains("data-st-ai-form",html);
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.PostAsync("/Admin/Summary",AdminListContextTests.Fields(html,
            ("from","2026-01-01"),("to","2026-01-31"),("period","Day")))).StatusCode);
    }
    [Fact]
    public async Task Apercu_razor_et_pdf_restent_disponibles_apres_un_changement_de_langue()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        var report=AdminReportPdfTests.Example with { Data = AdminReportPdfTests.Example.Data with { Today = AdminReportPdfTests.Example.Data.Today! with {
            Date = DateOnly.FromDateTime(factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime) } } };
        factory.Services.GetRequiredService<AdminReportCache>().Save(actor.Id,"fr",["SuperAdmin"],report);
        using var client=await TestAccounts.LoginAsync(factory,actor);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        var latest=await client.GetAsync("/Admin/LatestSummary");
        Assert.Equal(HttpStatusCode.OK,latest.StatusCode);
        Assert.True(latest.Headers.CacheControl?.NoStore);
        using var json=JsonDocument.Parse(await latest.Content.ReadAsStringAsync());
        Assert.Equal(report.GeneratedAt,json.RootElement.GetProperty("generatedAt").GetDateTime().ToUniversalTime());
        Assert.Equal("2026-11-01",json.RootElement.GetProperty("data").GetProperty("from").GetString());
        var pdf=await client.GetAsync("/Admin/SummaryPdf?generatedAt="+Uri.EscapeDataString(report.GeneratedAt.ToString("O")));
        Assert.Equal(HttpStatusCode.OK,pdf.StatusCode);
        Assert.Equal("application/pdf",pdf.Content.Headers.ContentType?.MediaType);
    }
}
