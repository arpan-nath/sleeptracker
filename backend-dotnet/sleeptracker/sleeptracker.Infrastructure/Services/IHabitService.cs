// Services/IHabitService.cs — suivi des habitudes de vie (une entrée par jour et par utilisateur)
using sleeptracker.Models;

namespace sleeptracker.Services;

public enum HabitEntrySaveResult
{
    Saved,
    /// <summary>Une autre entrée existe déjà pour cette date (index unique UserId + Date).</summary>
    DuplicateDate,
    NotFound
}

public interface IHabitService
{
    /// <summary>Journées de l'utilisateur, de la plus récente à la plus ancienne, avec leur score d'habitudes.</summary>
    Task<IReadOnlyList<HabitDay>> GetEntriesAsync(string userId);

    /// <summary>La journée (lue sans suivi EF), ou null si elle n'existe pas ou appartient à un autre utilisateur.</summary>
    Task<HabitEntry?> GetEntryAsync(string userId, int id);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. La commande est supposée déjà validée.</summary>
    Task<HabitEntrySaveResult> SaveAsync(string userId, SaveHabitEntryCommand command);

    Task<bool> DeleteAsync(string userId, int id);
}
