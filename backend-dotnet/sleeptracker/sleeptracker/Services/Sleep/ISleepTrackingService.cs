// Services/Sleep/ISleepTrackingService.cs — suivi du sommeil : entrées, durée réelle, score de la nuit
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Sleep;

namespace sleeptracker.Services;

public interface ISleepTrackingService
{
    /// <summary>Nuits de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<SleepEntryDto>> GetEntriesAsync(string userId, CancellationToken cancellationToken = default);

    Task<SleepEntryDto?> GetEntryAsync(string userId, int id, CancellationToken cancellationToken = default);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. Valide la commande côté service avant toute écriture ; renvoie les erreurs par champ.</summary>
    Task<SaveResult<SleepEntrySaveResult>> SaveAsync(string userId, SaveSleepEntryCommand command, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saisie express (« comme hier ») : la nuit à enregistrer pour <paramref name="date"/>, la nuit de la veille dont les
    /// valeurs sont reprises (null s'il n'y en a pas) et si la date est déjà saisie.
    /// </summary>
    Task<ExpressEntryDto> GetExpressEntryAsync(string userId, DateOnly date, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enregistre la nuit de <paramref name="date"/> avec les valeurs de la veille (sans les notes), avec les mêmes règles
    /// que <see cref="SaveAsync"/>. <see cref="SleepEntrySaveResult.NoPreviousNight"/> s'il n'y a rien à reprendre.
    /// </summary>
    Task<SaveResult<SleepEntrySaveResult>> SaveLikePreviousNightAsync(string userId, DateOnly date, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string userId, int id, CancellationToken cancellationToken = default);

    /// <summary>Durée réelle = (lever − coucher) − endormissement − réveils × minutes par réveil, et écart à l'objectif.</summary>
    Task<SleepDurationDto> CalculateDurationAsync(
        string userId, TimeOnly bedtime, TimeOnly wakeTime, int sleepOnsetMinutes, int awakenings, CancellationToken cancellationToken = default);
}
