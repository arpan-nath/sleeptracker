// Controllers/Mvc/ReportsController.cs — page « Mes rapports » (cahier des charges 4.F), d'après
// documentation/templates/reports/. Ne dépend que de IReportService : aucun calcul ni accès aux données ici.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models.ViewModels.Reports;
using sleeptracker.Services.Reports;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
public sealed class ReportsController(IReportService reports) : Controller
{
    public const string StatusKey = "ReportsStatus";

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException("Utilisateur connecté sans identifiant (claim NameIdentifier absent).");

    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken cancellationToken, int? previewId = null)
    {
        var page = await reports.GetPageAsync(UserId, previewId ?? id, cancellationToken);
        if (previewId is null && id is not null && page.Selected?.Id != id) return NotFound();
        var preview = page.Reports.FirstOrDefault(item => item.Id == previewId);
        return View(ReportsViewModel.From(page, new ReportRequestForm(), TempData[StatusKey] as string) with
        {
            PreviewId = previewId,
            PreviewReady = preview is null ? null : !preview.IsPending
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
                TempData[StatusKey] = "queued";
                return RedirectToAction(nameof(Index), new { previewId = result.ReportId });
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

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PreviewStatus(int id, CancellationToken cancellationToken)
    {
        var ready = await reports.IsReadyAsync(UserId, id, cancellationToken);
        return ready is null ? NotFound() : Json(new { ready });
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Preview(int id, CancellationToken cancellationToken)
    {
        var file = await reports.GetPreviewPdfAsync(UserId, id, cancellationToken);
        if (file is null) return NotFound();
        Response.Headers.ContentDisposition = "inline";
        return File(file.Content, "application/pdf", enableRangeProcessing: true);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
    {
        var file = await reports.GetPdfAsync(UserId, id, cancellationToken);
        return file is null ? NotFound() : File(file.Content, "application/pdf", file.FileName);
    }
}
