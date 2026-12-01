namespace sleeptracker.Models;

/// <summary>
/// Expérience personnelle de l'utilisateur (évolution #56) : la plus récente seulement, une ligne par utilisateur.
/// Le contenu des expériences (titre, durée, règle) est fixé dans le code (ExperimentCatalog) ; seule la clé est stockée.
/// </summary>
public class UserExperiment
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;

    /// <summary>Clé d'une expérience de ExperimentCatalog (ex. « no-screens »).</summary>
    public string ExperimentKey { get; set; } = string.Empty;

    /// <summary>Jour du lancement (fuseau de l'utilisateur) ; la première nuit de l'expérience est celle du lendemain.</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Jour de l'arrêt avant la fin prévue ; null si l'expérience n'a pas été arrêtée.</summary>
    public DateOnly? StoppedOn { get; set; }

    public DateTime CreatedAt { get; set; }
}
