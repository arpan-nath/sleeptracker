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
    public async Task<IActionResult> Index(int? id, CancellationToken cancellationToken)
    {
        var page = await reports.GetPageAsync(UserId, id, cancellationToken);
        if (id is not null && page.Selected?.Id != id) return NotFound();
        return View(ReportsViewModel.From(page, new ReportRequestForm(), TempData[StatusKey] as string));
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
                return RedirectToAction(nameof(Index));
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
    public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
    {
        var file = await reports.GetPdfAsync(UserId, id, cancellationToken);
        return file is null ? NotFound() : File(file.Content, "application/pdf", file.FileName);
    }
}
