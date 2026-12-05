// Anciennes routes MVC des rapports (issue #86) : la page renvoie vers l'écran React avec ses paramètres, les PDF déjà
// publiés (aperçu, téléchargement) restent servis, et le rapport ou le PDF d'un autre utilisateur est introuvable (404).
// Les règles de la page elle-même (période par défaut, refus en 422) sont testées sur /api/reports (Api/ReportsApiTests).
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Options;
using sleeptracker.Controllers;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Reports;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Reports;

namespace sleeptracker.Tests.Controllers;

public sealed class ReportsControllerTests
{
    private const string ReactReports = "http://localhost:5173/app/reports";
    private static readonly DateOnly Today = new(2026, 11, 20);

    private static ReportsController Controller(Reports service, string? status = null)
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")], "test"))
        };
        return new ReportsController(service, Options.Create(new IdentityServerSettings()))
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new TempProvider(status))
        };
    }

    private sealed class TempProvider(string? status) : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) =>
            status is null ? new Dictionary<string, object>() : new Dictionary<string, object> { [ReportsController.StatusKey] = status };
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed class Reports : IReportService
    {
        public ReportRequestResult Result { get; set; } = new(ReportRequestStatus.Queued, 1, []);
        public List<string> Users { get; } = [];

        public Task<ReportsPageDto> GetPageAsync(string userId, int? selectedId, CancellationToken cancellationToken = default)
        {
            Users.Add(userId);
            return Task.FromResult(new ReportsPageDto { Today = Today, LastNightDate = Today.AddDays(-1), GenerationAvailable = true });
        }

        public Task<ReportRequestResult> RequestAsync(string userId, DateOnly? start, DateOnly? end, CancellationToken cancellationToken = default)
        {
            Users.Add(userId);
            return Task.FromResult(Result);
        }

        public ReportEmailStatus EmailStatus { get; set; } = ReportEmailStatus.Queued;

        public Task<ReportEmailStatus> SendByEmailAsync(string userId, int reportId, CancellationToken cancellationToken = default)
        {
            Users.Add(userId);
            return Task.FromResult(EmailStatus);
        }

        public ReportFileDto? File { get; init; }
        public bool? Ready { get; init; }

        public Task<bool?> IsReadyAsync(string userId, int reportId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Ready);

        public Task<ReportFileDto?> GetPreviewPdfAsync(string userId, int reportId, CancellationToken cancellationToken = default) =>
            Task.FromResult(File);

        public Task<ReportFileDto?> GetPdfAsync(string userId, int reportId, CancellationToken cancellationToken = default)
        {
            Users.Add(userId);
            return Task.FromResult(File);
        }
    }

    [Theory]
    [InlineData(null, null, null, ReactReports)]
    [InlineData(7, null, null, ReactReports + "?id=7")]
    [InlineData(null, 9, null, ReactReports + "?requestId=9")]
    [InlineData(7, null, "emailed", ReactReports + "?id=7&status=emailed")]
    [InlineData(null, null, "<script>", ReactReports)]
    public async Task Page_redirige_vers_React_avec_ses_parametres(int? id, int? requestId, string? status, string expected)
    {
        var redirect = Assert.IsType<RedirectResult>(await Controller(new Reports(), status).Index(id, CancellationToken.None, requestId));
        Assert.Equal(expected, redirect.Url);
    }

    [Fact]
    public async Task Rapport_introuvable_ou_d_un_autre_utilisateur_donne_404()
    {
        var controller = Controller(new Reports());

        Assert.IsType<NotFoundResult>(await controller.Download(42, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.Preview(42, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.PreviewStatus(42, CancellationToken.None));
    }

    [Fact]
    public async Task Le_PDF_s_affiche_en_ligne_et_le_telechargement_garde_son_nom()
    {
        var file = new ReportFileDto([1, 2, 3], "sleeptrack.pdf");
        var controller = Controller(new Reports { File = file, Ready = true });

        var preview = Assert.IsType<FileContentResult>(await controller.Preview(7, CancellationToken.None));
        var disposition = controller.Response.GetTypedHeaders().ContentDisposition!;
        Assert.Equal("inline", disposition.DispositionType.Value);
        Assert.Equal(file.FileName, disposition.FileNameStar.Value);
        Assert.True(preview.EnableRangeProcessing);
        Assert.Equal("application/pdf", preview.ContentType);
        Assert.Equal(file.Content, preview.FileContents);
        Assert.Empty(preview.FileDownloadName);

        var download = Assert.IsType<FileContentResult>(await controller.Download(7, CancellationToken.None));
        Assert.Equal(file.FileName, download.FileDownloadName);
        Assert.Equal(file.Content, download.FileContents);
    }

    [Fact]
    public async Task Ancien_lien_PDF_avec_un_autre_nom_de_fichier_donne_404()
    {
        var controller = Controller(new Reports { File = new ReportFileDto([1], "sleeptrack.pdf") });
        Assert.IsType<NotFoundResult>(await controller.Preview(7, CancellationToken.None, "autre.pdf"));
    }

    [Theory]
    [InlineData(ReportEmailStatus.Queued, "emailed")]
    [InlineData(ReportEmailStatus.Unavailable, "email-unavailable")]
    public async Task Envoi_par_courriel_redirige_vers_le_rapport_avec_son_message(ReportEmailStatus status, string message)
    {
        var service = new Reports { EmailStatus = status };
        var controller = Controller(service);

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Email(7, CancellationToken.None));

        Assert.Equal(7, redirect.RouteValues!["id"]);
        Assert.Equal(message, controller.TempData[ReportsController.StatusKey]);
        Assert.Equal("alice", Assert.Single(service.Users));
    }

    [Fact]
    public async Task Envoi_du_rapport_d_un_autre_utilisateur_donne_404() =>
        Assert.IsType<NotFoundResult>(await Controller(new Reports { EmailStatus = ReportEmailStatus.NotFound })
            .Email(7, CancellationToken.None));

    [Fact]
    public async Task Demande_acceptee_redirige_vers_le_suivi_du_rapport()
    {
        var service = new Reports();
        var controller = Controller(service);

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Create(
            new ReportRequestForm { DateRangeStart = Today.AddDays(-6), DateRangeEnd = Today }, CancellationToken.None));

        Assert.Equal(nameof(ReportsController.Index), redirect.ActionName);
        Assert.Equal(1, redirect.RouteValues!["requestId"]);
        Assert.All(service.Users, u => Assert.Equal("alice", u));
    }

    [Theory]
    [InlineData(ReportRequestStatus.InsufficientCredits)]
    [InlineData(ReportRequestStatus.AlreadyPending)]
    [InlineData(ReportRequestStatus.NoNights)]
    [InlineData(ReportRequestStatus.InvalidRange)]
    public async Task Demande_refusee_revient_sur_la_page_avec_la_periode_et_le_message(ReportRequestStatus status)
    {
        var controller = Controller(new Reports
        {
            Result = new(status, null, status == ReportRequestStatus.InvalidRange
                ? [new FieldError("DateRangeEnd", "future", "The end date cannot be in the future.")] : [])
        });

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Create(
            new ReportRequestForm { DateRangeStart = Today, DateRangeEnd = Today.AddDays(3) }, CancellationToken.None));

        Assert.Equal(nameof(ReportsController.Index), redirect.ActionName);
        Assert.Equal("2026-11-20", redirect.RouteValues!["start"]);
        Assert.Equal("2026-11-23", redirect.RouteValues!["end"]);
        Assert.Equal("request-failed", controller.TempData[ReportsController.StatusKey]);
    }
}
