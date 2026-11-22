using sleeptracker.Enums;

namespace sleeptracker.Models;

public class Order
{
    public int Id { get; set; }
    // Null après la suppression du compte (anonymisation)
    public string? UserId { get; set; }
    public AppUser? User { get; set; }
    // Forfait acheté. AmountUsd et CreditsGranted gardent le prix et les crédits au moment de l'achat,
    // même si le forfait change ensuite. Null pour une commande sans forfait.
    public int? CreditPackageId { get; set; }
    public CreditPackage? CreditPackage { get; set; }

    public string StripeSessionId { get; set; } = string.Empty;
    public decimal AmountUsd { get; set; }
    public OrderStatus Status { get; set; }
    public int CreditsGranted { get; set; }
    public DateTime CreatedAt { get; set; }
}
