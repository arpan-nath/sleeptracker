using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Models.ViewModels.AdminEquipment;
using sleeptracker.Services;
namespace sleeptracker.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = AdminEquipmentAccess.Policy)]
[Route("Admin/Equipment")]
[sleeptracker.Filters.AdminListContext("search", "categoryId", "page")]
public sealed class AdminEquipmentController(IAdminEquipmentService equipment, IStringLocalizer<SharedResource> localizer) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct, string? search = null, int? categoryId = null, int page = 1)
    {
        search = (search ?? "").Trim();
        if (!ModelState.IsValid || search.Length > 200) return BadRequest();
        var result = await equipment.GetPageAsync(page, ct, search, categoryId);
        return View(new EquipmentListViewModel(result.Items,
            await equipment.GetCategoriesAsync(ct), search, categoryId, result.Page, result.PageCount, result.Total));
    }
    [HttpGet("new")]
    public async Task<IActionResult> Create(CancellationToken ct) => View("Edit", await EditorAsync(null, new(), ct));
    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var e = await equipment.GetAsync(id, ct);
        if (e is null) return NotFound();
        return View(await EditorAsync(id, new EquipmentInputModel { Name=e.Name, Description=e.Description, ImageUrl=e.ImageUrl,
            AffiliateUrl=e.AffiliateUrl, CategoryId=e.CategoryId, DisplayOrder=e.DisplayOrder,
            NameEn=e.NameEn, DescriptionEn=e.DescriptionEn, NameEs=e.NameEs, DescriptionEs=e.DescriptionEs }, ct));
    }
    [HttpPost("new"), ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind(Prefix = "Form")] EquipmentInputModel form, CancellationToken ct) => SaveAsync(null, form, ct);
    [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] EquipmentInputModel form, CancellationToken ct) => SaveAsync(id, form, ct);
    private async Task<IActionResult> SaveAsync(int? id, EquipmentInputModel form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await equipment.SaveAsync(form.ToCommand(id), ct, User.FindFirstValue(ClaimTypes.NameIdentifier));
            if (result.Status == EquipmentSaveStatus.NotFound) return NotFound();
            if (result.Status == EquipmentSaveStatus.Saved)
            {
                TempData["AdminEquipmentStatus"] = id is null ? "Product created." : "Product updated.";
                return RedirectToAction(nameof(Index));
            }
            foreach (var error in result.Errors) ModelState.AddModelError("Form." + error.Field, localizer[error.MessageKey]);
        }
        Response.StatusCode = 400;
        return View("Edit", await EditorAsync(id, form, ct));
    }
    [HttpGet("{id:int}/delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var e = await equipment.GetAsync(id, ct);
        return e is null ? NotFound() : View(e);
    }
    [HttpPost("{id:int}/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        if (!await equipment.DeleteAsync(id, ct, User.FindFirstValue(ClaimTypes.NameIdentifier))) return NotFound();
        TempData["AdminEquipmentStatus"] = "Product deleted.";
        return RedirectToAction(nameof(Index));
    }
    private async Task<EquipmentEditorViewModel> EditorAsync(int? id, EquipmentInputModel form, CancellationToken ct) =>
        new(id, form, await equipment.GetCategoriesAsync(ct));
}
