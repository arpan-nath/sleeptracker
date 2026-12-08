// Areas/Identity/Pages/Account/Manage/SupportRequest.cshtml.cs — fil d'une demande d'assistance (#109) : lecture
// (marque la réponse du support comme lue), réponse de l'utilisateur et résolution.
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.DTOs.Support;
using sleeptracker.Models;
using sleeptracker.Services.Support;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class SupportRequestModel(ISupportService support, UserManager<AppUser> users) : PageModel
{
    public SupportThreadDto Thread { get; private set; } = null!;
    public string? Timezone { get; private set; }

    [BindProperty]
    public string? Body { get; set; }

    /// <summary>Confirmation après une action : created, sent ou resolved.</summary>
    public string? Status { get; private set; }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> OnGetAsync(int id, bool created = false, bool sent = false, bool resolved = false,
        CancellationToken ct = default)
    {
        Status = created ? "created" : sent ? "sent" : resolved ? "resolved" : null;
        return await LoadAsync(id, ct) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostReplyAsync(int id, CancellationToken ct)
    {
        ModelState.Clear();
        var result = await support.ReplyAsUserAsync(UserId, id, Body, ct);
        switch (result.Status)
        {
            case SupportResult.Saved: return RedirectToPage(new { id, sent = true });
            case SupportResult.NotFound: return NotFound();
            case SupportResult.Resolved: return RedirectToPage(new { id });
        }
        foreach (var error in result.Errors) ModelState.AddModelError(error.Field, error.MessageKey);
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return await LoadAsync(id, ct) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostResolveAsync(int id, CancellationToken ct) =>
        await support.ResolveAsUserAsync(UserId, id, ct) == SupportResult.NotFound
            ? NotFound()
            : RedirectToPage(new { id, resolved = true });

    private async Task<bool> LoadAsync(int id, CancellationToken ct)
    {
        if (await support.GetForUserAsync(UserId, id, ct) is not { } thread) return false;
        Thread = thread;
        Timezone = (await users.GetUserAsync(User))?.Timezone;
        return true;
    }
}
