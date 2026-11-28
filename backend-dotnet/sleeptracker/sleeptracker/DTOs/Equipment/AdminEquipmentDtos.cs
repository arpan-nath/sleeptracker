using sleeptracker.DTOs.Common;
namespace sleeptracker.DTOs.Equipment;

public sealed record AdminEquipmentDto(int Id, string Name, string Description, string? ImageUrl,
    string AffiliateUrl, int CategoryId, string CategoryName, int DisplayOrder, long AffiliateClickCount);
public sealed record SaveEquipmentCommand(int? Id, string Name, string Description, string? ImageUrl,
    string AffiliateUrl, int CategoryId, int DisplayOrder);
public enum EquipmentSaveStatus { Saved, NotFound, InvalidInput }
