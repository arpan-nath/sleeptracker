// Controllers/Mvc/ReportsController.cs — page « Mes rapports » (cahier des charges 4.F), d'après
// documentation/templates/reports/. Ne dépend que de IReportService : aucun calcul ni accès aux données ici.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Reports;
using sleeptracker.Services.Reports;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
public sealed class ReportsController(IReportService reports) : Controller
{
    public const string StatusKey = "ReportsStatus";
    public const string WeeklySummaryStatusKey = "WeeklySummaryStatus";

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException("Utilisateur connecté sans identifiant (claim NameIdentifier absent).");

    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken cancellationToken, int? requestId = null)
    {
        var page = await reports.GetPageAsync(UserId, requestId ?? id, cancellationToken);
        if (requestId is null && id is not null && page.Selected?.Id != id) return NotFound();
        var request = page.Reports.FirstOrDefault(item => item.Id == requestId);
        var status = requestId is not null && request is null ? "request-failed" : TempData[StatusKey] as string;
        return View(ReportsViewModel.From(page, new ReportRequestForm(), status) with
        {
            PendingRequestId = request is { IsPending: true } ? request.Id : null
        });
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
        var page = await reports.GetPageAsync(UserId, null, cancellationToken);
        return View(nameof(Index), ReportsViewModel.From(page, form, null));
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
        TempData[WeeklySummaryStatusKey] = saved ? (enabled.Value ? "enabled" : "disabled") : "unavailable";
        return RedirectToAction(nameof(Index), null, new { id }, "weekly-summary");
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
}
