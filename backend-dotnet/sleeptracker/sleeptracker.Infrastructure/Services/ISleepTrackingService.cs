// Services/ISleepTrackingService.cs — suivi du sommeil : entrées, durée réelle, score de la nuit
using sleeptracker.Models;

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
    /// <summary>Nuits de l'utilisateur, de la plus récente à la plus ancienne, avec durée réelle et score.</summary>
    Task<IReadOnlyList<SleepNight>> GetEntriesAsync(string userId);

    /// <summary>La nuit (lue sans suivi EF), ou null si elle n'existe pas ou appartient à un autre utilisateur.</summary>
    Task<SleepEntry?> GetEntryAsync(string userId, int id);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. La commande est supposée déjà validée.</summary>
    Task<SleepEntrySaveResult> SaveAsync(string userId, SaveSleepEntryCommand command);

    Task<bool> DeleteAsync(string userId, int id);

    /// <summary>Durée réelle = (lever − coucher) − endormissement − réveils × minutes par réveil, et objectif, en minutes.</summary>
    Task<SleepDuration> CalculateDurationAsync(
        string userId, TimeOnly bedtime, TimeOnly wakeTime, int sleepOnsetMinutes, int awakenings);
}
