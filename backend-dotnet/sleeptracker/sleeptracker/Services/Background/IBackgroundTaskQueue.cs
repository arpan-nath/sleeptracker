// Services/Background/IBackgroundTaskQueue.cs — met en file un traitement long (rapport PDF, envoi de courriel…)
// pour qu'il s'exécute hors de la requête HTTP, dans QueuedTaskWorker.
namespace sleeptracker.Services.Background;

/// <summary>
/// Traitement exécuté en arrière-plan. <paramref name="services"/> vient d'une portée DI créée pour cette tâche
/// seulement (DbContext propre) : ne jamais capturer un service de la requête ni le HttpContext dans le délégué.
/// </summary>
public delegate Task BackgroundWork(IServiceProvider services, CancellationToken cancellationToken);

public interface IBackgroundTaskQueue
{
    /// <summary>
    /// Ajoute la tâche à la file et retourne son identifiant, repris dans les journaux de la tâche.
    /// Retourne dès que la tâche est en file, sans attendre son exécution. Si la file est pleine,
    /// attend qu'une place se libère (ou l'annulation).
    /// </summary>
    /// <param name="name">Nom court du traitement pour les journaux (ex. « report-pdf ») : aucune donnée personnelle.</param>
    ValueTask<Guid> EnqueueAsync(string name, BackgroundWork work, CancellationToken cancellationToken = default);
}
