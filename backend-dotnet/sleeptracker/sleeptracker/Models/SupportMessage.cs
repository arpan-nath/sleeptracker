namespace sleeptracker.Models;

/// <summary>Message d'un fil d'assistance (#109), de l'utilisateur ou du support.</summary>
public sealed class SupportMessage
{
    public int Id { get; set; }
    public int SupportRequestId { get; set; }
    public SupportRequest Request { get; set; } = null!;

    /// <summary>Vrai pour une réponse du support : l'utilisateur la voit signée « Équipe SleepTrack ».</summary>
    public bool FromSupport { get; set; }

    /// <summary>
    /// Membre du support qui a répondu (visible seulement dans l'administration). Sans clé étrangère : le message
    /// reste dans le fil si ce compte est supprimé.
    /// </summary>
    public string? StaffUserId { get; set; }

    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
