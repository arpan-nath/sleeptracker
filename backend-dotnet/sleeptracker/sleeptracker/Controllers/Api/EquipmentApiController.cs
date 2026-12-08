using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api;

/// <summary>Catalogue public de matériel pour le client React ; les clics marchand et les j’aime réutilisent le même service que MVC.</summary>
[Route("api/equipment")]
public sealed class EquipmentApiController(
    IEquipmentService equipment,
    IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    private static readonly string[] Languages = ["fr", "en", "es"];

    /// <summary>Produits triés par ordre d’affichage, filtrables par plusieurs catégories.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<EquipmentApiListDto>(StatusCodes.Status200OK)]
    public async Task<EquipmentApiListDto> GetList(
        [FromQuery] int[]? categoryIds,
        [FromQuery] int? categoryId,
        [FromQuery] string? lang,
        CancellationToken cancellationToken = default)
    {
        UseLanguage(lang);
        var userId = await OptionalUserIdAsync();
        var requested = (categoryIds ?? [])
            .Concat(categoryId is { } legacyId ? [legacyId] : [])
            .ToArray();
        var list = await equipment.GetListByCategoriesAsync(requested, cancellationToken, userId);
        Response.Headers.CacheControl = "no-store";

        return new EquipmentApiListDto(
            list.Items.Select(item => new EquipmentApiItemDto(
                item.Id, item.Name, item.Description, item.ImageUrl, Localized(item.Category), item.Language,
                item.LikeCount, item.LikedByCurrentUser)).ToList(),
            list.Categories.Select(Localized).ToList(),
            list.SelectedCategoryIds);
    }

    [HttpGet("{id:int}/merchant")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Merchant(int id, CancellationToken ct)
    {
        var url = await equipment.RegisterAffiliateClickAsync(id, ct);
        return url is null ? NotFound() : Redirect(url);
    }

    /// <summary>Ajoute ou retire le j’aime de l’utilisateur connecté sur un produit visible.</summary>
    [HttpPost("{id:int}/like")]
    [ProducesResponseType<EquipmentLikeStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ToggleLike(int id, CancellationToken ct = default)
    {
        if (await equipment.ToggleLikeAsync(id, UserId, ct) is not { } result)
            return NotFoundProblem("This product does not exist.");
        return Ok(result);
    }

    private async Task<string?> OptionalUserIdAsync()
    {
        var auth = await HttpContext.AuthenticateAsync(ApiAuth.Scheme);
        if (!auth.Succeeded || auth.Principal?.HasClaim("scope", ApiAuth.ApiScope) != true)
            return null;
        return auth.Principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? auth.Principal.FindFirstValue("sub");
    }

    private EquipmentCategoryDto Localized(EquipmentCategoryDto category) =>
        category with { Name = Localizer[category.Name].Value };

    // La langue choisie dans React passe avant le cookie de culture des pages Razor.
    private static void UseLanguage(string? lang)
    {
        if (lang is null || !Languages.Contains(lang, StringComparer.Ordinal)) return;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(lang);
    }
}
