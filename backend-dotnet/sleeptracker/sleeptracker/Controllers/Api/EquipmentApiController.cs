using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Services;

namespace sleeptracker.Controllers.Api;

/// <summary>Catalogue public de matériel pour le client React ; les clics marchand réutilisent le même service que MVC.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/equipment")]
public sealed class EquipmentApiController(
    IEquipmentService equipment,
    IStringLocalizer<SharedResource> localizer) : ControllerBase
{
    private static readonly string[] Languages = ["fr", "en", "es"];

    /// <summary>Produits triés par ordre d’affichage, filtrables par plusieurs catégories.</summary>
    [HttpGet]
    [ProducesResponseType<EquipmentApiListDto>(StatusCodes.Status200OK)]
    public async Task<EquipmentApiListDto> GetList(
        [FromQuery] int[]? categoryIds,
        [FromQuery] int? categoryId,
        [FromQuery] string? lang,
        CancellationToken cancellationToken = default)
    {
        UseLanguage(lang);
        var requested = (categoryIds ?? [])
            .Concat(categoryId is { } legacyId ? [legacyId] : [])
            .ToArray();
        var list = await equipment.GetListByCategoriesAsync(requested, cancellationToken);
        Response.Headers.CacheControl = "no-store";

        return new EquipmentApiListDto(
            list.Items.Select(item => new EquipmentApiItemDto(
                item.Id, item.Name, item.Description, item.ImageUrl, Localized(item.Category), item.Language)).ToList(),
            list.Categories.Select(Localized).ToList(),
            list.SelectedCategoryIds);
    }

    [HttpGet("{id:int}/merchant")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Merchant(int id, CancellationToken ct)
    {
        var url = await equipment.RegisterAffiliateClickAsync(id, ct);
        return url is null ? NotFound() : Redirect(url);
    }

    private EquipmentCategoryDto Localized(EquipmentCategoryDto category) =>
        category with { Name = localizer[category.Name].Value };

    // La langue choisie dans React passe avant le cookie de culture des pages Razor.
    private static void UseLanguage(string? lang)
    {
        if (lang is null || !Languages.Contains(lang, StringComparer.Ordinal)) return;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(lang);
    }
}
