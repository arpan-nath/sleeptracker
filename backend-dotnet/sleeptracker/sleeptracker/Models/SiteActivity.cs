namespace sleeptracker.Models;

/// <summary>Un compte authentifié ayant utilisé une page ou une API durant une journée UTC.</summary>
public sealed class AccountActivityDay
{
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public DateOnly Date { get; set; }
}

/// <summary>Compteurs anonymes : aucune adresse IP, cookie visiteur ou identité de lecteur.</summary>
public sealed class ArticleVisitDay
{
    public int ArticleId { get; set; }
    public DateOnly Date { get; set; }
    public long Views { get; set; }
}

/// <summary>Date d'activation persistée, pour ne pas confondre absence de collecte et zéro visite.</summary>
public sealed class SiteActivityCollection
{
    public int Id { get; set; }
    public DateTime StartedAt { get; set; }
}
