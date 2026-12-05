using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Writers;
using sleeptracker.Services.Writers;

namespace sleeptracker.Controllers.Api;

[Route("api/writer-applications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WriterApplicationsApiController(
    IWriterApplicationService applications,
    IOptions<WriterApplicationOptions> options,
    IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    [HttpGet]
    public async Task<ActionResult<WriterApplicationMineResponse>> Get(CancellationToken cancellationToken)
    {
        var (latest, eligibility) = await applications.GetMineWithEligibilityAsync(UserId, cancellationToken);
        var response = new WriterApplicationMineResponse(
            await applications.IsWriterAsync(UserId, cancellationToken),
            options.Value.MaxCvSizeMb,
            latest is null ? null : new WriterApplicationMineDto(
                latest.Status.ToString(), latest.SubmittedAt, latest.RejectionReason),
            new WriterApplicationEligibilityMineDto(
                eligibility.Count,
                eligibility.Remaining,
                eligibility.ReapplyAt,
                eligibility.Blocker?.ToString(),
                eligibility.Max));

        return Ok(response);
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Submit(
        [FromForm] string? motivation,
        [FromForm] IFormFile? cv,
        CancellationToken cancellationToken)
    {
        if (cv is null || cv.Length == 0)
        {
            return UnprocessableProblem(
                "Your application was not sent. Check the fields and select your PDF again.",
                [new FieldError("Cv", "required", "Choose a valid, unencrypted PDF CV.")]);
        }

        if (cv.Length > options.Value.MaxCvBytes)
        {
            return UnprocessableProblem(
                "Your application was not sent. Check the fields and select your PDF again.",
                [new FieldError("Cv", "too_large", "The CV exceeds the allowed size.")]);
        }

        await using var stream = cv.OpenReadStream();
        var result = await applications.SubmitAsync(UserId, motivation, cv.FileName, stream, cancellationToken);
        if (result.Status == WriterApplicationResult.Forbidden) return Forbid();
        if (result.Status == WriterApplicationResult.NotFound) return NotFound();
        if (result.Status == WriterApplicationResult.InvalidInput)
        {
            return UnprocessableProblem(
                "Your application was not sent. Check the fields and select your PDF again.",
                result.Errors);
        }

        if (result.Status is WriterApplicationResult.Saved
            or WriterApplicationResult.AlreadySubmitted
            or WriterApplicationResult.AlreadyWriter
            or WriterApplicationResult.ReapplyTooSoon
            or WriterApplicationResult.LimitReached)
        {
            return Ok(new { status = result.Status.ToString() });
        }

        return ConflictProblem("Your application was not sent. Check the fields and select your PDF again.");
    }
}
