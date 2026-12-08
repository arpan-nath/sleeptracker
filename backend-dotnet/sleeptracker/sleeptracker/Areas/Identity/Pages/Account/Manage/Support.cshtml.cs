// Areas/Identity/Pages/Account/Manage/Support.cshtml.cs — « Assistance » (#109) : les demandes de l'utilisateur.
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.DTOs.Support;
using sleeptracker.Models;
using sleeptracker.Services.Support;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class SupportModel(ISupportService support, UserManager<AppUser> users) : PageModel
{
    public SupportPageDto Requests { get; private set; } = new([], 1, 1);
    public string? Timezone { get; private set; }

    public async Task OnGetAsync(int p = 1, CancellationToken ct = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        Timezone = (await users.GetUserAsync(User))?.Timezone;
        Requests = await support.GetMineAsync(userId, p, ct);
    }
}
