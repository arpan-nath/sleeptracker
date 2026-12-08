// Controllers/Api/Admin/AdminSupportApiController.cs — file du support dans le client React (#109) : demandes par
// statut, fil, réponse et résolution. Mêmes rôles que les pages Razor ; le service relit les droits en base.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Support;
using sleeptracker.Enums;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Support;

namespace sleeptracker.Controllers.Api.Admin;

[Authorize(Policy = ApiAuth.SupportPolicy)]
[Route("api/admin/support")]
public sealed class AdminSupportApiController(ISupportService support, IStringLocalizer<SharedResource> localizer)
    : AdminApiControllerBase(localizer)
{
    public sealed record MessageInput(string? Body);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, SupportRequestStatus status = SupportRequestStatus.Open, int page = 1)
    {
        if (!Enum.IsDefined(status)) return BadRequest();
        return Ok(await support.GetQueueAsync(status, page, ct));
    }

    /// <summary>Demandes qui attendent une réponse du support : compteur du menu d'administration.</summary>
    [HttpGet("open")]
    public async Task<IActionResult> Open(CancellationToken ct) => Ok(new { Open = await support.CountOpenAsync(ct) });

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var thread = await support.GetForStaffAsync(UserId, id, ct);
        return thread is null ? NotFoundProblem("This request was not found.") : Ok(new { Thread = thread, Self = thread.UserId == UserId });
    }

    [HttpPost("{id:int}/messages")]
    public async Task<IActionResult> Reply(int id, MessageInput input, CancellationToken ct)
    {
        var result = await support.ReplyAsStaffAsync(UserId, id, input.Body, ct);
        return result.Status == SupportResult.InvalidInput
            ? UnprocessableProblem("Your message was not sent. Check the highlighted field.", result.Errors)
            : Outcome(result.Status);
    }

    [HttpPost("{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id, CancellationToken ct) => Outcome(await support.ResolveAsStaffAsync(UserId, id, ct));

    private IActionResult Outcome(SupportResult status) => status switch
    {
        SupportResult.Saved => NoContent(),
        SupportResult.NotFound => NotFoundProblem("This request was not found."),
        SupportResult.Resolved => ConflictProblem("This request is already resolved."),
        _ => ForbiddenProblem()
    };
}
