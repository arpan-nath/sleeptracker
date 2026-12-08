namespace sleeptracker.DTOs.Equipment;

/// <summary>Produit affiché par le client React ; le lien affilié reste derrière la route de suivi des clics.</summary>
public sealed record EquipmentApiItemDto(
    int Id,
    string Name,
    string Description,
    string? ImageUrl,
    EquipmentCategoryDto Category,
    // Langue réelle du nom et de la description (fr, en, es), pour l'attribut lang des fiches (#96)
    string Language = "fr",
    int LikeCount = 0,
    bool LikedByCurrentUser = false);

public sealed record EquipmentApiListDto(
    IReadOnlyList<EquipmentApiItemDto> Items,
    IReadOnlyList<EquipmentCategoryDto> Categories,
    IReadOnlyList<int> SelectedCategoryIds);
