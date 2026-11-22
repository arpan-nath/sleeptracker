namespace sleeptracker.Models;

// Forfait de crédits en vente (remplace le forfait 30 crédits / 10 $ US codé en dur).
// Un forfait retiré de la vente passe à IsActive = false : il n'est jamais supprimé,
// pour garder le lien avec les commandes passées.
public class CreditPackage
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Credits { get; set; }

    public decimal PriceUsd { get; set; }

    public bool IsActive { get; set; }

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
