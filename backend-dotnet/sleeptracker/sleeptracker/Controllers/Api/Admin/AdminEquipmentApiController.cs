using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api.Admin;

[Authorize(Policy = ApiAuth.AdminEquipmentPolicy)]
[Route("api/admin/equipment")]
public sealed class AdminEquipmentApiController(IAdminEquipmentService equipment, IStringLocalizer<SharedResource> localizer)
    : AdminApiControllerBase(localizer)
{
    // Liste blanche : aucun compteur ni indicateur de mise en avant ne provient du client.
    // NameEn, DescriptionEn, NameEs, DescriptionEs : traductions facultatives (#96), le français reste obligatoire.
    public sealed record Input(string? Name, string? Description, string? ImageUrl, string? AffiliateUrl, int? CategoryId, int? DisplayOrder,
        string? NameEn = null, string? DescriptionEn = null, string? NameEs = null, string? DescriptionEs = null);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct, string? search = null, int? categoryId = null, int page = 1)
    {
        search = (search ?? "").Trim();
        if (search.Length > 200) return BadRequest();
        var result = await equipment.GetPageAsync(page, ct, search, categoryId);
        return Ok(new { Items = result.Items.Select(Translate), result.Page, result.PageCount, result.Total, Categories = await CategoriesAsync(ct) });
    }
    [HttpGet("categories")]
    public async Task<IActionResult> Categories(CancellationToken ct) => Ok(await CategoriesAsync(ct));
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct) => await equipment.GetAsync(id, ct) is { } product
        ? Ok(Translate(product)) : NotFound();
    [HttpPost]
    public Task<IActionResult> Create(Input input, CancellationToken ct) => Save(null, input, ct);
    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, Input input, CancellationToken ct) => Save(id, input, ct);
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) => await equipment.DeleteAsync(id, ct, UserId) ? NoContent() : NotFound();

    private async Task<IActionResult> Save(int? id, Input input, CancellationToken ct)
    {
        var errors = new List<FieldError>();
        if (string.IsNullOrWhiteSpace(input.Name)) errors.Add(new("Name", "required", "Enter the product name."));
        if (string.IsNullOrWhiteSpace(input.Description)) errors.Add(new("Description", "required", "Describe the product."));
        if (string.IsNullOrWhiteSpace(input.AffiliateUrl)) errors.Add(new("AffiliateUrl", "required", "Enter the merchant link starting with http:// or https://."));
        if (input.CategoryId is null) errors.Add(new("CategoryId", "required", "Choose a product category."));
        if (input.DisplayOrder is null) errors.Add(new("DisplayOrder", "required", "Enter a whole number for the display order."));
        if (errors.Count > 0) return UnprocessableProblem("The product was not saved. Check the fields below.", errors);
        var result = await equipment.SaveAsync(new(id, input.Name!, input.Description!, input.ImageUrl, input.AffiliateUrl!, input.CategoryId!.Value, input.DisplayOrder!.Value,
            input.NameEn, input.DescriptionEn, input.NameEs, input.DescriptionEs), ct, UserId);
        return result.Status switch {
            EquipmentSaveStatus.Saved => NoContent(),
            EquipmentSaveStatus.NotFound => NotFound(),
            _ => UnprocessableProblem("The product was not saved. Check the fields below.", result.Errors)
        };
    }
    private AdminEquipmentDto Translate(AdminEquipmentDto product) => product with { CategoryName = Localizer[product.CategoryName] };
    private async Task<IReadOnlyList<EquipmentCategoryDto>> CategoriesAsync(CancellationToken ct) =>
        (await equipment.GetCategoriesAsync(ct)).Select(c => c with { Name = Localizer[c.Name] }).ToArray();
}
