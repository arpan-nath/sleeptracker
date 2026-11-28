// Controllers/Mvc/EquipmentController.cs — matériel pour mieux dormir (cahier des charges 4.G), page publique de
// produits affiliés. Filtre par catégorie en GET (?categoryId=2). Aucun calcul ni accès aux données ici.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[AllowAnonymous]
public class EquipmentController(IEquipmentService equipment) : Controller
{
    [HttpGet("Equipment/{id:int}/merchant")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Merchant(int id, CancellationToken cancellationToken)
    {
        var url = await equipment.RegisterAffiliateClickAsync(id, cancellationToken);
        return url is null ? NotFound() : Redirect(url);
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? categoryId, CancellationToken cancellationToken) =>
        View(await equipment.GetListAsync(categoryId, cancellationToken));
}
