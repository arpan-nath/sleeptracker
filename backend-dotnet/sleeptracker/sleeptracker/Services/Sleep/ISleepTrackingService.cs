// Services/Sleep/ISleepTrackingService.cs — suivi du sommeil : entrées, durée réelle, score de la nuit
using sleeptracker.Services.Validation;
using sleeptracker.DTOs.Sleep;

namespace sleeptracker.Services;

public enum SleepEntrySaveResult
{
    Saved,
    /// <summary>Une autre entrée existe déjà pour cette date (index unique UserId + Date).</summary>
    DuplicateDate,
    /// <summary>L'endormissement et les réveils dépassent le temps passé au lit.</summary>
    InvalidDuration,
    NotFound,
    InvalidInput
}

public interface ISleepTrackingService
{
    /// <summary>Nuits de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<SleepEntryDto>> GetEntriesAsync(string userId);

    Task<SleepEntryDto?> GetEntryAsync(string userId, int id);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. Valide la commande côté service avant toute écriture ; renvoie les erreurs par champ.</summary>
    Task<SaveResult<SleepEntrySaveResult>> SaveAsync(string userId, SaveSleepEntryCommand command);

    Task<bool> DeleteAsync(string userId, int id);

    /// <summary>Durée réelle = (lever − coucher) − endormissement − réveils × minutes par réveil, et écart à l'objectif.</summary>
    Task<SleepDurationDto> CalculateDurationAsync(
        string userId, TimeOnly bedtime, TimeOnly wakeTime, int sleepOnsetMinutes, int awakenings);
}
