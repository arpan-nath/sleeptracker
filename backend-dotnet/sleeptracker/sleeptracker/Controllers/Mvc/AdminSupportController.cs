// Controllers/Mvc/AdminSupportController.cs — file du support (#109) : demandes par statut, fil, réponse et résolution.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.DTOs.Support;
using sleeptracker.Enums;
using sleeptracker.Services.Support;

namespace sleeptracker.Controllers;

[Authorize(Policy = SupportAccess.Policy)]
[Route("Admin/Support")]
[sleeptracker.Filters.AdminListContext("status", "page")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminSupportController(ISupportService support) : Controller
{
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("")]
    public async Task<IActionResult> Index(SupportRequestStatus status = SupportRequestStatus.Open, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(status)) return BadRequest();
        return View(await support.GetQueueAsync(status, page, ct));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, bool sent = false, bool resolved = false, CancellationToken ct = default)
    {
        var thread = await support.GetForStaffAsync(ActorId, id, ct);
        if (thread is null) return NotFound();
        ViewData["Status"] = sent ? "sent" : resolved ? "resolved" : null;
        return View(thread);
    }

    [HttpPost("{id:int}/reply"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, string? body, string? returnUrl, CancellationToken ct)
    {
        var result = await support.ReplyAsStaffAsync(ActorId, id, body, ct);
        switch (result.Status)
        {
            case SupportResult.Saved: return RedirectToAction(nameof(Details), new { id, sent = true, returnUrl });
            case SupportResult.NotFound: return NotFound();
            case SupportResult.Forbidden: return Forbid();
            case SupportResult.Resolved: return RedirectToAction(nameof(Details), new { id, returnUrl });
        }
        foreach (var error in result.Errors) ModelState.AddModelError(error.Field, error.MessageKey);
        ViewData["Body"] = body;
        Response.StatusCode = StatusCodes.Status400BadRequest;
        var thread = await support.GetForStaffAsync(ActorId, id, ct);
        return thread is null ? NotFound() : View(nameof(Details), thread);
    }

    [HttpPost("{id:int}/resolve"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(int id, string? returnUrl, CancellationToken ct) =>
        await support.ResolveAsStaffAsync(ActorId, id, ct) switch
        {
            SupportResult.NotFound => NotFound(),
            SupportResult.Forbidden => Forbid(),
            _ => RedirectToAction(nameof(Details), new { id, resolved = true, returnUrl })
        };
}
