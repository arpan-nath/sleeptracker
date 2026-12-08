// Controllers/Mvc/EquipmentController.cs — matériel pour mieux dormir (cahier des charges 4.G), page publique de
// produits affiliés. Filtre multi-catégories en GET (?categoryIds=1&categoryIds=2 ; rétrocompatibilité ?categoryId=2) et j’aime.
// Aucun calcul ni accès aux données ici.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

public class EquipmentController(IEquipmentService equipment) : Controller
{
    [HttpGet("Equipment/{id:int}/merchant")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Merchant(int id, CancellationToken cancellationToken)
    {
        var url = await equipment.RegisterAffiliateClickAsync(id, cancellationToken);
        return url is null ? NotFound() : Redirect(url);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Index(
        [FromQuery] int[]? categoryIds,
        [FromQuery] int? categoryId,
        CancellationToken cancellationToken = default)
    {
        var requested = new List<int>();
        if (categoryIds is { Length: > 0 })
            requested.AddRange(categoryIds);
        if (categoryId is { } legacyId)
            requested.Add(legacyId);

        return View(await equipment.GetListByCategoriesAsync(requested, cancellationToken, CurrentUserId()));
    }

    [HttpPost("Equipment/{id:int}/like")]
    [Authorize(Policy = "UserSpace")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLike(int id, string? returnUrl, CancellationToken cancellationToken = default)
    {
        if (CurrentUserId() is not { } userId) return Forbid();
        var status = await equipment.ToggleLikeAsync(id, userId, cancellationToken);
        if (status is null) return NotFound();
        if (WantsJson()) return Ok(status);
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(Index));
    }

    private string? CurrentUserId() =>
        User.Identity?.IsAuthenticated == true
            ? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")
            : null;

    private bool WantsJson() =>
        Request.Headers.Accept.Any(h => h?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);
}
