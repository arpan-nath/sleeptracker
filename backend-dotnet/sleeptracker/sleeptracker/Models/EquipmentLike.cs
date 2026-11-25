namespace sleeptracker.Models;

public class EquipmentLike
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public int EquipmentId { get; set; }
    public Equipment Equipment { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
