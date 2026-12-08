// DTOs/Equipment/EquipmentDtos.cs — produits affiliés de /Equipment, déjà triés et filtrés par IEquipmentService.
namespace sleeptracker.DTOs.Equipment;

public sealed record EquipmentCategoryDto(int Id, string Name);

public sealed record EquipmentLikeStatusDto(bool Liked, int LikeCount);

public sealed record EquipmentItemDto(
    int Id,
    string Name,
    string Description,
    string? ImageUrl,
    string AffiliateUrl,
    EquipmentCategoryDto Category,
    // Langue réelle du nom et de la description (fr, en, es) : le français de repli garde son attribut lang (#96)
    string Language = "fr",
    int LikeCount = 0,
    bool LikedByCurrentUser = false);

public sealed record EquipmentListDto
{
    public IReadOnlyList<EquipmentItemDto> Items { get; init; } = [];
    /// <summary>Catégories qui ont au moins un produit (aucun filtre qui ne mène à rien).</summary>
    public IReadOnlyList<EquipmentCategoryDto> Categories { get; init; } = [];
    /// <summary>Catégories filtrées (vide = toutes). Les identifiants inconnus ou sans produit sont ignorés.</summary>
    public IReadOnlyList<int> SelectedCategoryIds { get; init; } = [];
    /// <summary>Filtre unique appliqué (compatibilité ascendante) ; null si aucune ou plusieurs catégories.</summary>
    public int? CategoryId => SelectedCategoryIds.Count == 1 ? SelectedCategoryIds[0] : null;
}
