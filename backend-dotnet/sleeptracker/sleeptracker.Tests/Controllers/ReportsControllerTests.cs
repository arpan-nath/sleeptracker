// « Mes rapports » : l'utilisateur vient de la session, une demande refusée réaffiche la page en 422 avec son message,
// et le rapport ou le PDF d'un autre utilisateur est introuvable (404).
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using sleeptracker.Controllers;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Reports;
using sleeptracker.Services.Reports;

namespace sleeptracker.Tests.Controllers;

public sealed class ReportsControllerTests
{
    private static readonly DateOnly Today = new(2026, 11, 20);

    private static ReportsController Controller(Reports service)
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")], "test"))
        };
        return new ReportsController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new TempProvider())
        };
    }

    private sealed class TempProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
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

    [Fact]
    public async Task Page_propose_les_7_jours_qui_finissent_a_la_derniere_nuit()
    {
        var view = Assert.IsType<ViewResult>(await Controller(new Reports()).Index(null, CancellationToken.None));

        var model = Assert.IsType<ReportsViewModel>(view.Model);
        Assert.Equal(Today.AddDays(-7), model.Form.DateRangeStart);
        Assert.Equal(Today.AddDays(-1), model.Form.DateRangeEnd);
    }

    [Fact]
    public async Task Rapport_introuvable_ou_d_un_autre_utilisateur_donne_404()
    {
        var controller = Controller(new Reports());

        Assert.IsType<NotFoundResult>(await controller.Index(42, CancellationToken.None));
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
    [InlineData(ReportRequestStatus.InsufficientCredits, "You need at least 1 available credit to generate a report.")]
    [InlineData(ReportRequestStatus.AlreadyPending, "A report for this period is already being generated.")]
    [InlineData(ReportRequestStatus.NoNights, "No night is recorded in this period. Choose dates with recorded nights.")]
    public async Task Demande_refusee_reaffiche_la_page_en_422(ReportRequestStatus status, string message)
    {
        var controller = Controller(new Reports { Result = status });

        var view = Assert.IsType<ViewResult>(await controller.Create(new ReportRequestForm(), CancellationToken.None));

        Assert.Equal(nameof(ReportsController.Index), view.ViewName);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, controller.Response.StatusCode);
        Assert.Equal(message, Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage);
    }

    [Fact]
    public async Task Erreur_de_plage_est_liee_a_son_champ()
    {
        var controller = Controller(new Reports
        {
            Result = new(ReportRequestStatus.InvalidRange, null,
                [new FieldError("DateRangeEnd", "future", "The end date cannot be in the future.")])
        });

        var form = new ReportRequestForm { DateRangeStart = Today, DateRangeEnd = Today.AddDays(3) };
        var view = Assert.IsType<ViewResult>(await controller.Create(form, CancellationToken.None));

        Assert.Same(form, Assert.IsType<ReportsViewModel>(view.Model).Form);
        Assert.True(controller.ModelState.ContainsKey("Form.DateRangeEnd"));
    }
}
