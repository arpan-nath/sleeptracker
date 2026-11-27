// Services/Scoring/ISleepScoreService.cs — calcule et enregistre les SleepScore d'un utilisateur (EF Core).
using sleeptracker.DTOs.Scoring;

namespace sleeptracker.Services.Scoring;

public interface ISleepScoreService
{
    /// <summary>
    /// Calcule et enregistre (insertion ou mise à jour, clé UserId + Date) le score de la nuit <paramref name="date"/>,
    /// puis recalcule les nuits existantes des Routine.WindowDays − 1 jours suivants, dont la régularité dépend de cette nuit.
    /// Si la nuit n'existe plus, son score est supprimé et les jours suivants sont recalculés.
    /// </summary>
    /// <returns>Le score enregistré pour <paramref name="date"/>, ou null si la nuit n'existe pas.</returns>
    Task<SleepScoreDto?> ComputeAndSaveAsync(string userId, DateOnly date, CancellationToken cancellationToken = default);

    /// <summary>Recalcule tous les scores de l'utilisateur (après un changement de barème) et supprime ceux sans nuit.</summary>
    /// <returns>Le nombre de scores enregistrés.</returns>
    Task<int> RecalculateAllAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Scores enregistrés de l'utilisateur entre deux dates incluses, triés par date (lecture seule).</summary>
    Task<IReadOnlyList<SleepScoreDto>> GetScoresAsync(string userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}
