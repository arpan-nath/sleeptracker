using sleeptracker.Enums;

namespace sleeptracker.Models;

/// <summary>
/// Demande d'assistance (#109) : un problème, un fil de messages entre l'utilisateur et le support.
/// Supprimée en cascade avec le compte de l'utilisateur.
/// </summary>
public sealed class SupportRequest
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public SupportTopic Topic { get; set; }
    public SupportRequestStatus Status { get; set; }

    /// <summary>
    /// Rapport joint (référence seulement, sans clé étrangère) : un rapport peut être supprimé ensuite, la demande
    /// garde alors son numéro et l'affiche comme « Rapport supprimé ».
    /// </summary>
    public int? ReportId { get; set; }

    public DateTime CreatedAt { get; set; }
    /// <summary>Dernier message ou changement de statut : ordre des listes.</summary>
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    /// <summary>Réponse du support que l'utilisateur n'a pas encore lue (compteur de l'en-tête).</summary>
    public bool UserHasUnread { get; set; }

    public List<SupportMessage> Messages { get; set; } = [];
}
