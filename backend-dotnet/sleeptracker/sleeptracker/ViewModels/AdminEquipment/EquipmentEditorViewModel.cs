using System.ComponentModel.DataAnnotations;
using sleeptracker.DTOs.Equipment;
namespace sleeptracker.Models.ViewModels.AdminEquipment;

public sealed class EquipmentInputModel
{
    [Required(ErrorMessage = "A value is required.")] public string Name { get; set; } = "";
    [Required(ErrorMessage = "A value is required.")] public string Description { get; set; } = "";
    public string? ImageUrl { get; set; }
    [Required(ErrorMessage = "A value is required.")] public string AffiliateUrl { get; set; } = "";
    [Required(ErrorMessage = "A value is required.")] public int? CategoryId { get; set; }
    [Required(ErrorMessage = "A value is required.")] public int? DisplayOrder { get; set; } = 0;
    public SaveEquipmentCommand ToCommand(int? id) => new(id, Name, Description, ImageUrl, AffiliateUrl, CategoryId!.Value, DisplayOrder!.Value);
}
public sealed record EquipmentEditorViewModel(int? Id, EquipmentInputModel Form, IReadOnlyList<EquipmentCategoryDto> Categories);
