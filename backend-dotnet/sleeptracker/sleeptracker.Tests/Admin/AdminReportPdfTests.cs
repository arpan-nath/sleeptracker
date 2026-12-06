using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Services.Reports.Pdf;
using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Services.Admin.Ai;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminReportPdfTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    internal static AdminSummaryResult Example => new(
        new(new(2026,11,1),new(2026,11,30),new(2026,10,2),new(2026,10,31),[],
            [new("accounts",[new("All registered accounts",218),new("Pending writer applications",24)]),
             new("equipment",[new("Catalog products",26),new("All affiliate clicks",1203)])], new(new(2026,12,5), [new("applications",24,12),new("deletion",3)])),
        new("Bilan de démonstration — résumé vérifié : é, è, à, ñ.",
            [new("accounts",string.Join(" ",Enumerable.Repeat("Les comptes et les candidatures sont des données agrégées, sans information personnelle.",35)),"Examiner les candidatures en attente."),
             new("equipment","Le catalogue contient les produits disponibles. Les clics sont cumulés.","Vérifier les liens des produits.")],
            "Ces données fictives ne démontrent aucune causalité."),new(2026,12,5,12,0,0,DateTimeKind.Utc));

    [Theory]
    [InlineData("fr","Rapport IA administratif")]
    [InlineData("en","Administrative AI report")]
    [InlineData("es","Informe administrativo con IA")]
    public void Pdf_localise_pagine_et_conserve_les_chiffres(string language,string title)
    {
        var oldUi=CultureInfo.CurrentUICulture; var old=CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture=CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(language);
            using var scope=factory.Services.CreateScope();
            var bytes=scope.ServiceProvider.GetRequiredService<AdminReportPdf>().Render(Example);
            using var pdf=UglyToad.PdfPig.PdfDocument.Open(bytes);
            var content=string.Join(" ",pdf.GetPages().Select(p=>p.Text));
            Assert.Contains(title,content); Assert.Contains("218",content); Assert.Contains("1203",content.Replace("\u202f","").Replace("\u00a0","").Replace(",","").Replace(".","").Replace(" ",""));
            Assert.True(pdf.NumberOfPages>=2);
            Assert.Contains("2026-12-05",content);
            Assert.Contains(language == "fr" ? "À examiner aujourd" : language == "en" ? "To review today" : "Para revisar hoy", content);
            if(Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_PDF_OUTPUT") is {Length:>0} folder)
            { Directory.CreateDirectory(folder);File.WriteAllBytes(Path.Combine(folder,$"admin-report-{language}.pdf"),bytes); }
        } finally { CultureInfo.CurrentUICulture=oldUi; CultureInfo.CurrentCulture=old; }
    }
    [Fact]
    public async Task Export_exige_le_compte_la_langue_et_la_version_du_rapport()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var client=await TestAccounts.LoginAsync(factory,actor);client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var report=Example with { Data = Example.Data with { Today = Example.Data.Today! with { Date = DateOnly.FromDateTime(factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime) } } };
        factory.Services.GetRequiredService<AdminReportCache>().Save(actor.Id,"fr",["SuperAdmin"],report);
        var url="/Admin/SummaryPdf?generatedAt="+Uri.EscapeDataString(report.GeneratedAt.ToString("O"));
        var response=await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal("application/pdf",response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.AuditLogs.AnyAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.DownloadAdminReport));
        var downloaded = await client.GetAsync(url + "&download=true");
        Assert.Equal(HttpStatusCode.OK, downloaded.StatusCode);
        Assert.Equal("attachment", downloaded.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("application/pdf", downloaded.Content.Headers.ContentType?.MediaType);
        var trace = Assert.Single(await db.AuditLogs.Where(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.DownloadAdminReport).ToListAsync());
        Assert.Equal(AuditCategory.Report, trace.Category);
        Assert.Contains("2026-11-01", trace.Details!);
        Assert.Contains("GeneratedAt", trace.Details!);
        Assert.DoesNotContain("Bilan", trace.Details!);
        Assert.Equal("routine", sleeptracker.Services.AdminAuditFormatter.Importance(trace.Action));
        Assert.Equal(HttpStatusCode.Gone, (await client.GetAsync("/Admin/SummaryPdf?download=true&generatedAt=2020-01-01T00:00:00Z")).StatusCode);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.DownloadAdminReport));
        Assert.Equal(HttpStatusCode.Gone,(await client.GetAsync("/Admin/SummaryPdf?generatedAt=2020-01-01T00:00:00Z")).StatusCode);
        var other=await TestAccounts.CreateAsync(factory,"SuperAdmin");using var second=await TestAccounts.LoginAsync(factory,other);
        Assert.Equal(HttpStatusCode.Gone,(await second.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Gone,(await second.GetAsync(url + "&download=true")).StatusCode);
        Assert.False(await db.AuditLogs.AnyAsync(a => a.PerformedByUserId == other.Id && a.Action == AuditAction.DownloadAdminReport));
    }
}
