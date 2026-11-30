// Services/Equipment/IEquipmentService.cs — produits affiliés publics, triés par DisplayOrder.
using sleeptracker.DTOs.Equipment;

namespace sleeptracker.Services;

public interface IEquipmentService
{
    Task<string?> RegisterAffiliateClickAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Produits de la catégorie <paramref name="categoryId"/> (null = toutes), triés par DisplayOrder puis par nom.</summary>
    Task<EquipmentListDto> GetListAsync(int? categoryId, CancellationToken cancellationToken = default);

    /// <summary>Produits appartenant à l'une des catégories <paramref name="categoryIds"/> (vide ou null = toutes), triés par DisplayOrder puis par nom.</summary>
    Task<EquipmentListDto> GetListByCategoriesAsync(IEnumerable<int>? categoryIds, CancellationToken cancellationToken = default);
}
