using sleeptracker.DTOs.Equipment;
namespace sleeptracker.Models.ViewModels.AdminEquipment;
public sealed record EquipmentListViewModel(IReadOnlyList<AdminEquipmentDto> Products, IReadOnlyList<EquipmentCategoryDto> Categories, string Search, int? CategoryId, int Page = 1, int PageCount = 1, int Total = 0);
