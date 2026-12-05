using System.Security.Claims;
using sleeptracker.DTOs.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = AdminAccess.Policy)]
public sealed class AdminController(IAdminOverviewService overview, AdminStatisticsService statistics, sleeptracker.Services.Admin.Ai.AdminSummaryService summary) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken, DateOnly? from = null, DateOnly? to = null, StatisticsPeriod period = StatisticsPeriod.Day)
    {
        AddDateError(nameof(from), from, "Enter a valid start date.");
        AddDateError(nameof(to), to, "Enter a valid end date.");
        if (ModelState.GetFieldValidationState(nameof(period)) == ModelValidationState.Invalid)
        {
            ModelState.Remove(nameof(period));
            ModelState.AddModelError(nameof(period), "Choose a valid grouping.");
        }
        if (ModelState.IsValid && statistics.ValidateSelection(from, to, period) is { } error)
            ModelState.AddModelError(error.Field, error.Message);

        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId)) return Forbid();
        var model = await overview.GetAsync(actorId, cancellationToken);
        if (ModelState.IsValid)
        {
            var results = await statistics.GetAsync(actorId, from, to, period, cancellationToken);
            return View(model with { Statistics = new(results.From, results.To, results.Period, results) });
        }

        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        StatisticsPeriod? selected = ModelState.GetFieldValidationState(nameof(period)) == ModelValidationState.Invalid ? null : period;
        return View(model with { Statistics = new(from, to, selected, null) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("admin-summary")]
    public async Task<IActionResult> Summary(DateOnly? from, DateOnly? to, StatisticsPeriod period, CancellationToken ct)
    {
        if (!ModelState.IsValid || from is null || to is null || statistics.ValidateSelection(from, to, period) is not null)
            return UnprocessableEntity(new { error = "invalid_selection" });
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actor)) return Forbid();
        try { return Json(await summary.GenerateAsync(actor, from.Value, to.Value, period, ct)); }
        catch (UnauthorizedAccessException) { return StatusCode(403); }
        catch (ArgumentException) { return UnprocessableEntity(new { error = "invalid_selection" }); }
        catch (TimeoutException) { return StatusCode(504, new { error = "timeout" }); }
        catch (InvalidOperationException) { return StatusCode(503, new { error = "unavailable" }); }
    }

    [HttpGet]
    public async Task<IActionResult> LatestSummary(DateOnly? from, DateOnly? to, StatisticsPeriod? period, CancellationToken ct)
    {
        if (!ModelState.IsValid || (period.HasValue && !Enum.IsDefined(period.Value))) return BadRequest();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actor)) return Forbid();
        try
        {
            var report = await summary.LatestAsync(actor,from,to,period,ct);
            return report is null ? NoContent() : Json(report);
        }
        catch (UnauthorizedAccessException) { return StatusCode(403); }
    }

    [HttpGet]
    public async Task<IActionResult> SummaryPdf(DateTimeOffset? generatedAt,
        [FromServices] sleeptracker.Services.Reports.Pdf.AdminReportPdf pdf, CancellationToken ct)
    {
        if (!ModelState.IsValid || generatedAt is null) return BadRequest();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actor)) return Forbid();
        try
        {
            var report = await summary.LatestAsync(actor,null,null,null,ct);
            if (report is null || report.GeneratedAt != generatedAt.Value.UtcDateTime) return StatusCode(410);
            var bytes = pdf.Render(report);
            // Recontrôler les droits avant la restitution d'un document potentiellement long à composer.
            if (await summary.LatestAsync(actor,null,null,null,ct) != report) return StatusCode(410);
            return File(bytes,"application/pdf");
        }
        catch (UnauthorizedAccessException) { return StatusCode(403); }
    }

    private void AddDateError(string field, DateOnly? value, string message)
    {
        if (!Request.Query.ContainsKey(field) || value.HasValue) return;
        ModelState.Remove(field);
        ModelState.AddModelError(field, message);
    }
}
