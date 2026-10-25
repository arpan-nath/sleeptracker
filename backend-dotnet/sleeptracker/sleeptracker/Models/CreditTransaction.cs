using sleeptracker.Enums;

namespace sleeptracker.Models;

public class CreditTransaction
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public CreditTransactionType Type { get; set; }
    public int Amount { get; set; }
    public int Balance { get; set; }
    public string ReferenceId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
