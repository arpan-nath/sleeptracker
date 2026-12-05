using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Equipment;
namespace sleeptracker.Services;

public interface IAdminEquipmentService
{
    Task<AdminCatalogPage<AdminEquipmentDto>> GetPageAsync(int page, CancellationToken ct = default, string? search = null, int? categoryId = null);
    Task<IReadOnlyList<AdminEquipmentDto>> GetListAsync(CancellationToken ct = default, string? search = null, int? categoryId = null);
    Task<AdminEquipmentDto?> GetAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<EquipmentCategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<SaveResult<EquipmentSaveStatus>> SaveAsync(SaveEquipmentCommand command, CancellationToken ct = default, string? actorId = null);
    Task<bool> DeleteAsync(int id, CancellationToken ct = default, string? actorId = null);
}
