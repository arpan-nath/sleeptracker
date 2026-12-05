// Controllers/Mvc/EquipmentController.cs — matériel pour mieux dormir (cahier des charges 4.G), page publique de
// produits affiliés. La liste est dans le client React ; cette route conserve les anciennes adresses et le suivi marchand.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers;

[AllowAnonymous]
public class EquipmentController(IEquipmentService equipment, IOptions<IdentityServerSettings> identityServer) : Controller
{
    [HttpGet("Equipment/{id:int}/merchant")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Merchant(int id, CancellationToken cancellationToken)
    {
        var url = await equipment.RegisterAffiliateClickAsync(id, cancellationToken);
        return url is null ? NotFound() : Redirect(url);
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index(
        [FromQuery] int[]? categoryIds,
        [FromQuery] int? categoryId)
    {
        // /Equipment était public : garder ses liens partageables en envoyant les filtres vers le client React.
        var ids = (categoryIds ?? [])
            .Concat(categoryId is { } legacyId ? [legacyId] : [])
            .Distinct();
        var query = QueryString.Create(ids.Select(id =>
            new KeyValuePair<string, string?>("categoryIds", id.ToString(System.Globalization.CultureInfo.InvariantCulture))))
            .ToUriComponent();

        var reactOrigin = identityServer.Value.ReactOrigins.FirstOrDefault();
        var destination = Uri.TryCreate(reactOrigin, UriKind.Absolute, out var origin)
                          && (origin.Scheme == Uri.UriSchemeHttp || origin.Scheme == Uri.UriSchemeHttps)
            ? origin.GetLeftPart(UriPartial.Authority) + "/app/equipment"
            : Url.Content("~/app/equipment");
        return Redirect(destination + query);
    }
}
