// Services/Experiments/IExperimentService.cs — expériences personnelles (évolution #56) : lancer, suivre et arrêter
// une expérience du catalogue, et comparer le Score de sommeil moyen avant et pendant.
using sleeptracker.DTOs.Experiments;

namespace sleeptracker.Services.Experiments;

public enum ExperimentStartResult
{
    Started,
    /// <summary>Clé absente du catalogue.</summary>
    UnknownExperiment,
    /// <summary>Une expérience est déjà en cours : il faut l'arrêter avant d'en commencer une autre.</summary>
    AlreadyRunning
}

public interface IExperimentService
{
    /// <summary>Catalogue et expérience retenue, avec la comparaison calculée à la date <paramref name="today"/>.</summary>
    Task<ExperimentsDto> GetAsync(string userId, DateOnly today, CancellationToken cancellationToken = default);

    /// <summary>Lance l'expérience <paramref name="key"/> aujourd'hui ; remplace la dernière expérience terminée.</summary>
    Task<ExperimentStartResult> StartAsync(string userId, string? key, DateOnly today, CancellationToken cancellationToken = default);

    /// <summary>
    /// Arrête l'expérience en cours, seulement si c'est bien celle affichée (<paramref name="key"/> lancée le
    /// <paramref name="startDate"/>) ; false s'il n'y en a pas ou si elle a été remplacée entre-temps (autre onglet).
    /// </summary>
    Task<bool> StopAsync(string userId, string? key, DateOnly startDate, DateOnly today, CancellationToken cancellationToken = default);
}
