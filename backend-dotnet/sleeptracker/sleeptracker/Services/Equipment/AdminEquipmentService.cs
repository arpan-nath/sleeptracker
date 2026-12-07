using sleeptracker.Enums;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Models;
using sleeptracker.Services.Validation;
namespace sleeptracker.Services;

public sealed class AdminEquipmentService(ApplicationDbContext db) : IAdminEquipmentService
{
    private static readonly Expression<Func<Equipment, AdminEquipmentDto>> Projection = e => new(
        e.Id, e.Name, e.Description, e.ImageUrl, e.AffiliateUrl, e.CategoryId, e.Category.Name, e.DisplayOrder, e.AffiliateClickCount);
    private IQueryable<Equipment> Filtered(string? search = null, int? categoryId = null)
    {
        var term = (search ?? "").Trim().ToUpperInvariant();
        var query = db.Equipment.AsNoTracking();
        if (term.Length > 0) query = query.Where(e => e.Name.ToUpper().Contains(term));
        if (categoryId.HasValue) query = query.Where(e => e.CategoryId == categoryId);
        return query;
    }

    public async Task<IReadOnlyList<AdminEquipmentDto>> GetListAsync(CancellationToken ct = default, string? search = null, int? categoryId = null) =>
        await Filtered(search, categoryId).OrderBy(e => e.DisplayOrder).ThenBy(e => e.Name).ThenBy(e => e.Id).Select(Projection).ToListAsync(ct);

    public async Task<AdminCatalogPage<AdminEquipmentDto>> GetPageAsync(int page, CancellationToken ct = default, string? search = null, int? categoryId = null)
    {
        var query = Filtered(search, categoryId);
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / 20d));
        page = Math.Clamp(page, 1, pages);
        var items = await query.OrderBy(e => e.DisplayOrder).ThenBy(e => e.Name).ThenBy(e => e.Id).Skip((page - 1) * 20).Take(20).Select(Projection).ToListAsync(ct);
        return new(items, page, pages, total);
    }

    public Task<AdminEquipmentDto?> GetAsync(int id, CancellationToken ct = default) =>
        db.Equipment.AsNoTracking().Where(e => e.Id == id).Select(Projection).SingleOrDefaultAsync(ct);
    public async Task<IReadOnlyList<EquipmentCategoryDto>> GetCategoriesAsync(CancellationToken ct = default) =>
        await db.EquipmentCategories.AsNoTracking().OrderBy(c => c.Name).Select(c => new EquipmentCategoryDto(c.Id, c.Name)).ToListAsync(ct);

    public async Task<SaveResult<EquipmentSaveStatus>> SaveAsync(SaveEquipmentCommand command, CancellationToken ct = default, string? actorId = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        ct.ThrowIfCancellationRequested();
        var name = command.Name?.Trim() ?? "";
        var description = command.Description?.Trim() ?? "";
        var affiliate = command.AffiliateUrl?.Trim() ?? "";
        var image = string.IsNullOrWhiteSpace(command.ImageUrl) ? null : command.ImageUrl.Trim();
        var errors = new List<FieldError>();
        if (name.Length is 0 or > 200) errors.Add(new("Name", "invalid_length", "A product name of 1 to 200 characters is required."));
        if (description.Length == 0) errors.Add(new("Description", "required", "A product description is required."));
        if (affiliate.Length > 1000 || !EquipmentService.IsSafeMerchantUrl(affiliate))
            errors.Add(new("AffiliateUrl", "invalid_url", "Use an HTTP or HTTPS affiliate URL without credentials."));
        if (image is not null && (image.Length > 1000 || !ImageUrlRules.IsAllowed(image)))
            errors.Add(new("ImageUrl", "invalid_url", "Use an HTTP or HTTPS image URL without credentials, or a path starting with /img/ that contains only unaccented letters, digits, hyphens, underscores and dots."));
        if (!await db.EquipmentCategories.AnyAsync(c => c.Id == command.CategoryId, ct))
            errors.Add(new("CategoryId", "unknown_category", "Select an existing product category."));
        if (errors.Count > 0) return new(EquipmentSaveStatus.InvalidInput, errors);
        var product = command.Id is { } id ? await db.Equipment.SingleOrDefaultAsync(e => e.Id == id, ct) : null;
        if (command.Id is not null && product is null) return EquipmentSaveStatus.NotFound;
        if (product is null) { product = new Equipment(); db.Equipment.Add(product); }
        // Ne jamais écraser le compteur, IsFeatured ou IsSponsored avec des données du formulaire.
        product.Name = name; product.Description = description; product.ImageUrl = image;
        product.AffiliateUrl = affiliate; product.CategoryId = command.CategoryId; product.DisplayOrder = command.DisplayOrder;
        if (command.Id is null)
            await AuditTrail.SaveCreationAsync(db, actorId, AuditAction.CreateEquipment, AuditCategory.Equipment,
                () => new { EquipmentId = product.Id }, ct);
        else
        {
            AuditTrail.Add(db, actorId, AuditAction.UpdateEquipment, AuditCategory.Equipment, new { EquipmentId = product.Id });
            await db.SaveChangesAsync(ct);
        }
        return EquipmentSaveStatus.Saved;
    }
    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default, string? actorId = null)
    {
        var product = await db.Equipment.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (product is null) return false;
        db.Equipment.Remove(product);
        AuditTrail.Add(db, actorId, AuditAction.DeleteEquipment, AuditCategory.Equipment, new { EquipmentId = id });
        await db.SaveChangesAsync(ct);
        return true;
    }
}
