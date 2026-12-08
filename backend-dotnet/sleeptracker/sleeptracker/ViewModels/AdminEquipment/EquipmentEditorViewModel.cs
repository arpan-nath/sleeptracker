using System.ComponentModel.DataAnnotations;
using sleeptracker.DTOs.Equipment;
namespace sleeptracker.Models.ViewModels.AdminEquipment;

public sealed class EquipmentInputModel
{
    [Required(ErrorMessage = "Enter the product name.")] public string Name { get; set; } = "";
    [Required(ErrorMessage = "Describe the product.")] public string Description { get; set; } = "";
    public string? ImageUrl { get; set; }
    [Required(ErrorMessage = "Enter the merchant link starting with http:// or https://.")] public string AffiliateUrl { get; set; } = "";
    [Required(ErrorMessage = "Choose a product category.")] public int? CategoryId { get; set; }
    [Required(ErrorMessage = "Enter a whole number for the display order.")] public int? DisplayOrder { get; set; } = 0;
    // Traductions facultatives (#96) : validées par le service (nom et description ensemble)
    public string? NameEn { get; set; }
    public string? DescriptionEn { get; set; }
    public string? NameEs { get; set; }
    public string? DescriptionEs { get; set; }
    public SaveEquipmentCommand ToCommand(int? id) => new(id, Name, Description, ImageUrl, AffiliateUrl, CategoryId!.Value, DisplayOrder!.Value,
        NameEn, DescriptionEn, NameEs, DescriptionEs);
}
public sealed record EquipmentEditorViewModel(int? Id, EquipmentInputModel Form, IReadOnlyList<EquipmentCategoryDto> Categories);
