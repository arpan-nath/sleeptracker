using sleeptracker.Enums;

namespace sleeptracker.Models;

public class Order
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public string StripeSessionId { get; set; } = string.Empty;
    public decimal AmountUsd { get; set; }
    public OrderStatus Status { get; set; }
    public int CreditsGranted { get; set; }
    public DateTime CreatedAt { get; set; }
}
