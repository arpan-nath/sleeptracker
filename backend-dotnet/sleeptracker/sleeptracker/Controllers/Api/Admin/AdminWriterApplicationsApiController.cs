using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Writers;
using sleeptracker.Enums;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Writers;

namespace sleeptracker.Controllers.Api.Admin;

// Interface React uniquement ; les décisions et la protection des CV restent dans le service partagé avec Razor.
[Authorize(Policy = ApiAuth.WriterReviewPolicy)]
[Route("api/admin/writer-applications")]
public sealed class AdminWriterApplicationsApiController(IWriterApplicationService applications,
    IStringLocalizer<SharedResource> localizer) : AdminApiControllerBase(localizer)
{
    public sealed record DecisionInput(bool? Accepted, string? Reason);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, int page = 1, string? search = null, WriterApplicationStatus? status = null)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequest();
        return Ok(await applications.GetListAsync(page, ct, search, status));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var application = await applications.GetAsync(id, ct);
        return application is null ? NotFound() : Ok(new { Application = application, Self = application.UserId == UserId });
    }

    [HttpGet("{id:int}/cv")]
    public async Task<IActionResult> Cv(int id, CancellationToken ct)
    {
        var content = await applications.GetCvAsync(UserId, id, ct);
        if (content is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "sandbox";
        return File(content, "application/pdf", $"candidature-{id}-cv.pdf");
    }

    [HttpPost("{id:int}/decision")]
    public async Task<IActionResult> Decide(int id, DecisionInput input, CancellationToken ct)
    {
        if (input.Accepted is null) return BadRequest();
        var result = await applications.DecideAsync(UserId, id, input.Accepted.Value, input.Reason, ct);
        return result.Status switch {
            WriterApplicationResult.Forbidden => ForbiddenProblem(),
            WriterApplicationResult.NotFound => NotFound(),
            // Comme Razor, une décision déjà prise renvoie vers sa lecture ; jamais de deuxième mutation.
            WriterApplicationResult.Saved or WriterApplicationResult.AlreadyDecided =>
                Ok(new { AlreadyDecided = result.Status == WriterApplicationResult.AlreadyDecided }),
            _ => UnprocessableProblem("Check the highlighted fields before continuing.", result.Errors)
        };
    }
}
