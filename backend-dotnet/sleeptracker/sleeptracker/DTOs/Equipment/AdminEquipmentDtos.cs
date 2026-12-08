using sleeptracker.DTOs.Common;
namespace sleeptracker.DTOs.Equipment;

// Name et Description : version française (référence). DisplayName : nom dans la langue d'interface, sinon en
// français ; DisplayLanguage : sa langue réelle (attribut lang). NameEn, DescriptionEn, NameEs, DescriptionEs : traductions saisies, null si absentes (#96).
public sealed record AdminEquipmentDto(int Id, string Name, string Description, string? ImageUrl,
    string AffiliateUrl, int CategoryId, string CategoryName, int DisplayOrder, long AffiliateClickCount,
    string DisplayName, string DisplayLanguage, string? NameEn, string? DescriptionEn, string? NameEs, string? DescriptionEs);
// Traductions : nom et description null (champs absents) = inchangée ; vides = retirée ; une traduction demande les deux champs.
public sealed record SaveEquipmentCommand(int? Id, string Name, string Description, string? ImageUrl,
    string AffiliateUrl, int CategoryId, int DisplayOrder,
    string? NameEn = null, string? DescriptionEn = null, string? NameEs = null, string? DescriptionEs = null);
public enum EquipmentSaveStatus { Saved, NotFound, InvalidInput }
