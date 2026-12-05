// Controllers/Mvc/ReportsController.cs — conserve les anciennes routes des rapports : la page redirige vers React,
// tandis que la prévisualisation et le téléchargement des PDF restent compatibles avec les liens déjà publiés.
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Reports;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
public sealed class ReportsController(
    IReportService reports,
    IOptions<IdentityServerSettings>? identityServer = null) : Controller
{
    public const string StatusKey = "ReportsStatus";
    public const string WeeklySummaryStatusKey = "WeeklySummaryStatus";

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException("Utilisateur connecté sans identifiant (claim NameIdentifier absent).");

    [HttpGet]
    public Task<IActionResult> Index(
        int? id,
        CancellationToken cancellationToken = default,
        int? requestId = null,
        DateOnly? start = null,
        DateOnly? end = null)
    {
        _ = cancellationToken;
        var status = TempData[StatusKey] as string;
        var weeklyStatus = TempData[WeeklySummaryStatusKey] as string;
        return Task.FromResult<IActionResult>(Redirect(ReactPageUrl(id, requestId, start, end, status, weeklyStatus)));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = nameof(ReportsViewModel.Form))] ReportRequestForm form, CancellationToken cancellationToken)
    {
        var result = await reports.RequestAsync(UserId, form.DateRangeStart, form.DateRangeEnd, cancellationToken);
        switch (result.Status)
        {
            case ReportRequestStatus.Queued:
                return RedirectToAction(nameof(Index), new { requestId = result.ReportId });
            case ReportRequestStatus.InvalidRange:
                foreach (var error in result.Errors)
                    ModelState.AddModelError($"{nameof(ReportsViewModel.Form)}.{error.Field}", error.MessageKey);
                break;
            default:
                ModelState.AddModelError(string.Empty, result.Status switch
                {
                    ReportRequestStatus.NoNights => "No night is recorded in this period. Choose dates with recorded nights.",
                    ReportRequestStatus.InsufficientCredits => "You need at least 1 available credit to generate a report.",
                    ReportRequestStatus.AlreadyPending => "A report for this period is already being generated.",
                    _ => "Report generation is not available at the moment. No credit was used."
                });
                break;
        }

        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        TempData[StatusKey] = "request-failed";
        return RedirectToAction(nameof(Index), new
        {
            start = form.DateRangeStart?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            end = form.DateRangeEnd?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Email(int id, CancellationToken cancellationToken)
    {
        var status = await reports.SendByEmailAsync(UserId, id, cancellationToken);
        if (status == ReportEmailStatus.NotFound) return NotFound();
        TempData[StatusKey] = status == ReportEmailStatus.Queued ? "emailed" : "email-unavailable";
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WeeklySummary(bool? enabled, int? id,
        [FromServices] WeeklySummaryService summary, CancellationToken cancellationToken)
    {
        if (enabled is null) return BadRequest();
        var saved = await summary.SetSubscriptionAsync(UserId, enabled.Value, cancellationToken);
        var status = saved ? (enabled.Value ? "enabled" : "disabled") : "unavailable";
        return Redirect(ReactPageUrl(id, weeklyStatus: status) + "#weekly-summary");
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PreviewStatus(int id, CancellationToken cancellationToken)
    {
        var ready = await reports.IsReadyAsync(UserId, id, cancellationToken);
        return ready is null ? NotFound() : Json(new { ready });
    }

    [HttpGet("Reports/Preview/{id:int?}")]
    [HttpGet("Reports/Pdf/{id:int}/{fileName}", Name = "ReportPdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Preview(int id, CancellationToken cancellationToken, string? fileName = null)
    {
        var file = await reports.GetPreviewPdfAsync(UserId, id, cancellationToken);
        if (file is null || (fileName is not null && fileName != file.FileName)) return NotFound();
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(file.FileName);
        Response.GetTypedHeaders().ContentDisposition = disposition;
        return File(file.Content, "application/pdf", enableRangeProcessing: true);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
    {
        var file = await reports.GetPdfAsync(UserId, id, cancellationToken);
        return file is null ? NotFound() : File(file.Content, "application/pdf", file.FileName);
    }

    private string ReactPageUrl(
        int? id = null,
        int? requestId = null,
        DateOnly? start = null,
        DateOnly? end = null,
        string? status = null,
        string? weeklyStatus = null)
    {
        var reactOrigin = identityServer?.Value.ReactOrigins?.FirstOrDefault();
        var destination = Uri.TryCreate(reactOrigin, UriKind.Absolute, out var origin)
                          && (origin.Scheme == Uri.UriSchemeHttp || origin.Scheme == Uri.UriSchemeHttps)
            ? origin.GetLeftPart(UriPartial.Authority) + ApiAuth.ReactBasePath + "reports"
            : $"{Request.PathBase}{ApiAuth.ReactBasePath}reports";

        var query = QueryString.Empty;
        if (id is { } selectedId) query = query.Add("id", selectedId.ToString(CultureInfo.InvariantCulture));
        if (requestId is { } pendingId) query = query.Add("requestId", pendingId.ToString(CultureInfo.InvariantCulture));
        if (start is { } rangeStart) query = query.Add("start", rangeStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (end is { } rangeEnd) query = query.Add("end", rangeEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (status is "emailed" or "email-unavailable" or "request-failed") query = query.Add("status", status);
        if (weeklyStatus is "enabled" or "disabled" or "unavailable") query = query.Add("weeklyStatus", weeklyStatus);
        return destination + query.ToUriComponent();
    }
}
