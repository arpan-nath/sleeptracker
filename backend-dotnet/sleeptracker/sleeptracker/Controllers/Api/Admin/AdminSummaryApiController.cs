using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services;
using sleeptracker.Services.Admin.Ai;
using sleeptracker.Services.Reports.Pdf;

namespace sleeptracker.Controllers.Api.Admin;

// Même service, cache, limite par compte et PDF que l'interface Razor ; authentification JWT.
[Route("api/admin/summary")]
public sealed class AdminSummaryApiController(AdminSummaryService summary, AdminStatisticsService statistics,
    AdminReportPdf pdf, TimeProvider clock, IStringLocalizer<SharedResource> localizer) : AdminApiControllerBase(localizer)
{
    public sealed record Selection(DateOnly? From, DateOnly? To, StatisticsPeriod Period = StatisticsPeriod.Day,
        StatisticsComparisonMode ComparisonMode = StatisticsComparisonMode.Previous, DateOnly? ReferenceFrom = null, DateOnly? ReferenceTo = null);

    [HttpGet("defaults")]
    public IActionResult Defaults()
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return Ok(new Selection(today.AddDays(-29), today));
    }

    [HttpPost, EnableRateLimiting("admin-summary")]
    public async Task<IActionResult> Generate(Selection input, CancellationToken ct)
    {
        if (input.From is null || input.To is null ||
            statistics.ValidateComparison(input.From, input.To, input.Period, input.ComparisonMode, input.ReferenceFrom, input.ReferenceTo) is not null)
            return UnprocessableProblem("The selected period is invalid. Update the filters.", []);
        try { return Ok(await summary.GenerateAsync(UserId, input.From.Value, input.To.Value, input.Period, ct, input.ComparisonMode, input.ReferenceFrom, input.ReferenceTo)); }
        catch (UnauthorizedAccessException) { return ForbiddenProblem(); }
        catch (ArgumentException) { return UnprocessableProblem("The selected period is invalid. Update the filters.", []); }
        catch (TimeoutException) { return Problem(statusCode: 504, title: Localizer["The AI took too long to respond. Try again."]); }
        catch (InvalidOperationException) { return Problem(statusCode: 503, title: Localizer["The AI is unavailable or its response could not be validated. Try again later."]); }
    }

    [HttpGet]
    public async Task<IActionResult> Latest(CancellationToken ct, DateOnly? from = null, DateOnly? to = null,
        StatisticsPeriod? period = null, StatisticsComparisonMode? comparisonMode = null, DateOnly? referenceFrom = null, DateOnly? referenceTo = null)
    {
        if ((period.HasValue && !Enum.IsDefined(period.Value)) || (comparisonMode.HasValue && !Enum.IsDefined(comparisonMode.Value))) return BadRequest();
        try {
            var report = await summary.LatestAsync(UserId, from, to, period, ct, comparisonMode, referenceFrom, referenceTo);
            return report is null ? NoContent() : Ok(report);
        }
        catch (UnauthorizedAccessException) { return ForbiddenProblem(); }
    }

    [HttpGet("pdf")]
    public async Task<IActionResult> Pdf(DateTimeOffset? generatedAt, CancellationToken ct, bool download = false)
    {
        if (generatedAt is null) return BadRequest();
        try {
            var report = await summary.LatestAsync(UserId, null, null, null, ct);
            if (report is null || report.GeneratedAt != generatedAt.Value.UtcDateTime) return StatusCode(410);
            var bytes = pdf.Render(report);
            if (await summary.LatestAsync(UserId, null, null, null, ct) != report) return StatusCode(410);
            if (download) {
                if (!await summary.RecordDownloadAsync(UserId, report, ct)) return StatusCode(410);
                return File(bytes, "application/pdf", $"sleeptrack-admin-{report.Data.From:yyyy-MM-dd}-{report.Data.To:yyyy-MM-dd}.pdf");
            }
            return File(bytes, "application/pdf");
        }
        catch (UnauthorizedAccessException) { return ForbiddenProblem(); }
    }
}
