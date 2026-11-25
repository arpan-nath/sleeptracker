// Services/Habits/IHabitService.cs — suivi des habitudes de vie (une entrée par jour et par utilisateur)
using sleeptracker.Services.Validation;
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Services;

public enum HabitEntrySaveResult
{
    Saved,
    /// <summary>Une autre entrée existe déjà pour cette date (index unique UserId + Date).</summary>
    DuplicateDate,
    NotFound,
    InvalidInput
}

public interface IHabitService
{
    /// <summary>Journées de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<HabitEntryDto>> GetEntriesAsync(string userId);

    Task<HabitEntryDto?> GetEntryAsync(string userId, int id);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. Valide la commande côté service avant toute écriture ; renvoie les erreurs par champ.</summary>
    Task<SaveResult<HabitEntrySaveResult>> SaveAsync(string userId, SaveHabitEntryCommand command);

    Task<bool> DeleteAsync(string userId, int id);
}
