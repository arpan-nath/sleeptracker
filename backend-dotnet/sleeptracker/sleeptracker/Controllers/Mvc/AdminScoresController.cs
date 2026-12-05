// Controllers/Mvc/AdminScoresController.cs — recalcul de tous les scores d'un utilisateur, sans interface :
// utile après un changement de barème (section "Scoring" de appsettings.json). Réservé au rôle SuperAdmin.
// Appel : POST /Admin/Scores/Recalculate/{userId} avec le jeton antiforgery d'une page de l'app (cookie de session).
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = SuperAdminRole)]
[Route("Admin/Scores")]
public class AdminScoresController(ISleepScoreService scores, UserManager<AppUser> users) : Controller
{
    public const string SuperAdminRole = "SuperAdmin";

    [HttpPost("Recalculate/{userId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Recalculate(string userId, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(userId) is null)
            return NotFound();

        var recalculated = await scores.RecalculateAllAsync(userId, cancellationToken);
        return Ok(new { userId, recalculated });
    }
}
