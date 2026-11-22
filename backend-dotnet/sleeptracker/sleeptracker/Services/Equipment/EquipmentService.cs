// Services/Equipment/EquipmentService.cs — produits affiliés avec EF Core, lecture seule sans suivi.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Equipment;

namespace sleeptracker.Services;

public sealed class EquipmentService(ApplicationDbContext db) : IEquipmentService
{
    public async Task<EquipmentListDto> GetListAsync(int? categoryId, CancellationToken cancellationToken = default)
    {
        var categories = await db.EquipmentCategories.AsNoTracking()
            .Where(c => c.Equipment.Any())
            .OrderBy(c => c.Name)
            .Select(c => new EquipmentCategoryDto(c.Id, c.Name))
            .ToListAsync(cancellationToken);

        // Un Id inconnu (lien modifié à la main) est ignoré plutôt que d'afficher une liste vide trompeuse
        categoryId = categories.Any(c => c.Id == categoryId) ? categoryId : null;

        var query = db.Equipment.AsNoTracking();
        if (categoryId is { } id)
            query = query.Where(e => e.CategoryId == id);

        var items = await query
            .OrderBy(e => e.DisplayOrder).ThenBy(e => e.Name)
            .Select(e => new EquipmentItemDto(e.Id, e.Name, e.Description, e.ImageUrl, e.AffiliateUrl,
                new EquipmentCategoryDto(e.Category.Id, e.Category.Name)))
            .ToListAsync(cancellationToken);

        return new EquipmentListDto { Items = items, Categories = categories, CategoryId = categoryId };
    }
}
