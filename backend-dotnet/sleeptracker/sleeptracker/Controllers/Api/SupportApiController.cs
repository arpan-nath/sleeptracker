// Controllers/Api/SupportApiController.cs — assistance de l'utilisateur dans le client React (#109) :
// ses demandes, le compteur de réponses non lues, l'ouverture d'une demande, le fil, la réponse et la résolution.
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Support;
using sleeptracker.Enums;
using sleeptracker.Services.Support;

namespace sleeptracker.Controllers.Api;

[Route("api/support")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SupportApiController(ISupportService support, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    public sealed record CreateInput(SupportTopic? Topic, string? Body, int? ReportId);
    public sealed record MessageInput(string? Body);

    [HttpGet]
    public async Task<ActionResult<SupportPageDto>> Index(CancellationToken ct, int page = 1) =>
        Ok(await support.GetMineAsync(UserId, page, ct));

    [HttpGet("unread")]
    public async Task<IActionResult> Unread(CancellationToken ct) => Ok(new { Unread = await support.CountUnreadAsync(UserId, ct) });

    [HttpGet("reports")]
    public async Task<ActionResult<IReadOnlyList<SupportReportDto>>> Reports(CancellationToken ct) =>
        Ok(await support.GetReportOptionsAsync(UserId, ct));

    [HttpPost]
    public async Task<IActionResult> Create(CreateInput input, CancellationToken ct)
    {
        var (result, id) = await support.CreateAsync(UserId, input.Topic, input.Body, input.ReportId, ct);
        return result.Status == SupportResult.Saved
            ? Ok(new { Id = id })
            : UnprocessableProblem("Your request was not sent. Check the highlighted fields.", result.Errors);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupportThreadDto>> Details(int id, CancellationToken ct) =>
        await support.GetForUserAsync(UserId, id, ct) is { } thread ? Ok(thread) : NotFoundProblem("This request was not found.");

    [HttpPost("{id:int}/messages")]
    public async Task<IActionResult> Reply(int id, MessageInput input, CancellationToken ct)
    {
        var result = await support.ReplyAsUserAsync(UserId, id, input.Body, ct);
        return Outcome(result.Status, () => UnprocessableProblem("Your message was not sent. Check the highlighted field.", result.Errors));
    }

    [HttpPost("{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id, CancellationToken ct) => Outcome(await support.ResolveAsUserAsync(UserId, id, ct), null);

    private IActionResult Outcome(SupportResult status, Func<IActionResult>? invalid) => status switch
    {
        SupportResult.Saved => NoContent(),
        SupportResult.NotFound => NotFoundProblem("This request was not found."),
        SupportResult.Resolved => ConflictProblem("This request is resolved. Open a new request if you still need help."),
        SupportResult.InvalidInput when invalid is not null => invalid(),
        _ => Forbid()
    };
}
