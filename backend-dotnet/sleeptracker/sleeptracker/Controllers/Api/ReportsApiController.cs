using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Net.Http.Headers;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Reports;

namespace sleeptracker.Controllers.Api;

[Route("api/reports")]
public sealed class ReportsApiController(
    IReportService reports,
    WeeklySummaryService weeklySummary,
    IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    [HttpGet]
    [ProducesResponseType<ReportsPageApiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReportsPageApiDto>> Get(
        [FromQuery] int? id,
        [FromQuery] int? requestId,
        [FromQuery] DateOnly? start,
        [FromQuery] DateOnly? end,
        [FromQuery] string? status,
        [FromQuery] string? weeklyStatus,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var page = await reports.GetPageAsync(UserId, requestId ?? id, cancellationToken);
        if (requestId is null && id is not null && page.Selected?.Id != id)
            return NotFoundProblem("This report does not exist.");

        var request = requestId is { } requestedId
            ? page.Reports.FirstOrDefault(item => item.Id == requestedId)
            : null;
        var notice = requestId is not null && request is null
            ? "request-failed"
            : status is "emailed" or "email-unavailable" or "request-failed" ? status : null;
        var weeklyNotice = weeklyStatus is "enabled" or "disabled" or "unavailable" ? weeklyStatus : null;

        var defaultEnd = page.LastNightDate is { } lastNight && lastNight <= page.Today ? lastNight : page.Today;
        return Ok(new ReportsPageApiDto(
            page,
            start ?? defaultEnd.AddDays(-6),
            end ?? defaultEnd,
            request is { IsPending: true } ? request.Id : null,
            notice,
            weeklyNotice,
            weeklySummary.IsAvailable,
            ReportOptions.MaxRangeDays));
    }

    [HttpPost]
    [ProducesResponseType<CreateReportApiDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create(CreateReportRequestApiDto request, CancellationToken cancellationToken)
    {
        var result = await reports.RequestAsync(UserId, request.DateRangeStart, request.DateRangeEnd, cancellationToken);
        switch (result.Status)
        {
            case ReportRequestStatus.Queued when result.ReportId is { } id:
                return AcceptedAtAction(nameof(Get), new { requestId = id }, new CreateReportApiDto(id));
            case ReportRequestStatus.InvalidRange:
                return UnprocessableProblem("The report was not requested. Check the dates below.", result.Errors);
            case ReportRequestStatus.NoNights:
                return UnprocessableProblem("The report was not requested. Check the dates below.",
                    [new FieldError("", "no_nights", "No night is recorded in this period. Choose dates with recorded nights.")]);
            case ReportRequestStatus.InsufficientCredits:
                return UnprocessableProblem("The report was not requested. Check the dates below.",
                    [new FieldError("", "insufficient_credits", "You need at least 1 available credit to generate a report.")]);
            case ReportRequestStatus.AlreadyPending:
                return ConflictProblem("A report for this period is already being generated.");
            default:
                return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: Localizer["Report generation is not available at the moment. No credit was used."]);
        }
    }

    [HttpPost("{id:int}/email")]
    [ProducesResponseType<ReportEmailApiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReportEmailApiDto>> Email(int id, CancellationToken cancellationToken)
    {
        var status = await reports.SendByEmailAsync(UserId, id, cancellationToken);
        if (status == ReportEmailStatus.NotFound) return NotFoundProblem("This report does not exist.");
        return Ok(new ReportEmailApiDto(status == ReportEmailStatus.Queued ? "emailed" : "email-unavailable"));
    }

    [HttpPost("weekly-summary")]
    [ProducesResponseType<WeeklySummaryApiDto>(StatusCodes.Status200OK)]
    public async Task<WeeklySummaryApiDto> WeeklySummary(
        WeeklySummaryRequestApiDto request,
        CancellationToken cancellationToken)
    {
        var enabled = request.Enabled!.Value;
        var saved = await weeklySummary.SetSubscriptionAsync(UserId, enabled, cancellationToken);
        var status = saved ? enabled ? "enabled" : "disabled" : "unavailable";
        return new WeeklySummaryApiDto(status, saved && enabled);
    }

    [HttpGet("{id:int}/status")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<ReportStatusApiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReportStatusApiDto>> Status(int id, CancellationToken cancellationToken)
    {
        var ready = await reports.IsReadyAsync(UserId, id, cancellationToken);
        return ready is null ? NotFoundProblem("This report does not exist.") : Ok(new ReportStatusApiDto(ready.Value));
    }

    [HttpGet("{id:int}/pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewPdf(int id, CancellationToken cancellationToken)
    {
        var file = await reports.GetPreviewPdfAsync(UserId, id, cancellationToken);
        if (file is null) return NotFoundProblem("This report does not exist.");
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(file.FileName);
        Response.GetTypedHeaders().ContentDisposition = disposition;
        return File(file.Content, "application/pdf", enableRangeProcessing: true);
    }

    [HttpGet("{id:int}/pdf/download")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadPdf(int id, CancellationToken cancellationToken)
    {
        var file = await reports.GetPdfAsync(UserId, id, cancellationToken);
        return file is null ? NotFoundProblem("This report does not exist.")
            : File(file.Content, "application/pdf", file.FileName, enableRangeProcessing: true);
    }
}
