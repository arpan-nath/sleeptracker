// Services/Sleep/ISleepTrackingService.cs — suivi du sommeil : entrées, durée réelle, score de la nuit
using sleeptracker.Models.ViewModels.Tracking;

namespace sleeptracker.Services;

public enum SleepEntrySaveResult
{
    Saved,
    /// <summary>Une autre entrée existe déjà pour cette date (index unique UserId + Date).</summary>
    DuplicateDate,
    /// <summary>L'endormissement et les réveils dépassent le temps passé au lit.</summary>
    InvalidDuration,
    NotFound
}

public interface ISleepTrackingService
{
    /// <summary>Nuits de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<SleepEntryViewModel>> GetEntriesAsync(string userId);

    Task<SleepEntryViewModel?> GetEntryAsync(string userId, int id);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. Le modèle est supposé déjà validé.</summary>
    Task<SleepEntrySaveResult> SaveAsync(string userId, SleepEntryInputModel input);

    Task<bool> DeleteAsync(string userId, int id);

    /// <summary>Durée réelle = (lever − coucher) − endormissement − réveils × minutes par réveil, et écart à l'objectif.</summary>
    Task<SleepDurationViewModel> CalculateDurationAsync(
        string userId, TimeOnly bedtime, TimeOnly wakeTime, int sleepOnsetMinutes, int awakenings);
}
