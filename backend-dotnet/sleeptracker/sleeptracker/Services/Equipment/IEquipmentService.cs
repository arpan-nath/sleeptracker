// Services/Equipment/IEquipmentService.cs — produits affiliés publics, triés par DisplayOrder, et j’aime.
using sleeptracker.DTOs.Equipment;

namespace sleeptracker.Services;

public interface IEquipmentService
{
    Task<string?> RegisterAffiliateClickAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Produits de la catégorie <paramref name="categoryId"/> (null = toutes), triés par DisplayOrder puis par nom.</summary>
    Task<EquipmentListDto> GetListAsync(int? categoryId, CancellationToken cancellationToken = default, string? currentUserId = null);

    /// <summary>Produits appartenant à l'une des catégories <paramref name="categoryIds"/> (vide ou null = toutes), triés par DisplayOrder puis par nom.</summary>
    Task<EquipmentListDto> GetListByCategoriesAsync(IEnumerable<int>? categoryIds, CancellationToken cancellationToken = default, string? currentUserId = null);

    /// <summary>Ajoute ou retire le j’aime de l’utilisateur sur un produit visible ; null si le produit n’existe pas ou n’est pas affichable.</summary>
    Task<EquipmentLikeStatusDto?> ToggleLikeAsync(int id, string userId, CancellationToken cancellationToken = default);
}
