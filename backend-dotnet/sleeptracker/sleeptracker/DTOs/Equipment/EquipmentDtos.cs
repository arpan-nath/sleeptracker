// DTOs/Equipment/EquipmentDtos.cs — produits affiliés de /Equipment, déjà triés et filtrés par IEquipmentService.
namespace sleeptracker.DTOs.Equipment;

public sealed record EquipmentCategoryDto(int Id, string Name);

public sealed record EquipmentItemDto(
    int Id,
    string Name,
    string Description,
    string? ImageUrl,
    string AffiliateUrl,
    EquipmentCategoryDto Category);

public sealed record EquipmentListDto
{
    public IReadOnlyList<EquipmentItemDto> Items { get; init; } = [];
    /// <summary>Catégories qui ont au moins un produit (aucun filtre qui ne mène à rien).</summary>
    public IReadOnlyList<EquipmentCategoryDto> Categories { get; init; } = [];
    /// <summary>Filtre appliqué ; null = toutes. Un Id inconnu est ignoré (null).</summary>
    public int? CategoryId { get; init; }
}
