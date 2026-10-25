using sleeptracker.Enums;

namespace sleeptracker.Models;

public class AuditLog
{
    public int Id { get; set; }
    public string PerformedByUserId { get; set; } = string.Empty;
    public AppUser PerformedByUser { get; set; } = null!;
    public string? AffectedUserId { get; set; }
    public AppUser? AffectedUser { get; set; }
    public AuditAction Action { get; set; }
    public AuditCategory Category { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
