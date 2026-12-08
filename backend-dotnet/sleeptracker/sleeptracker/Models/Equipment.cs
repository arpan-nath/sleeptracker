namespace sleeptracker.Models;

public class Equipment
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string AffiliateUrl { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public EquipmentCategory Category { get; set; } = null!;
    public int DisplayOrder { get; set; }
    public long AffiliateClickCount { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsSponsored { get; set; }
    public ICollection<EquipmentComment> Comments { get; set; } = new List<EquipmentComment>();
    public ICollection<EquipmentLike> Likes { get; set; } = new List<EquipmentLike>();
    public ICollection<EquipmentTranslation> Translations { get; set; } = new List<EquipmentTranslation>();
}
