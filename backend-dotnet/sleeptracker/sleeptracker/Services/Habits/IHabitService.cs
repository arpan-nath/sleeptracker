// Services/Habits/IHabitService.cs — suivi des habitudes de vie (une entrée par jour et par utilisateur)
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Services;

public interface IHabitService
{
    /// <summary>Journées de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<HabitEntryDto>> GetEntriesAsync(string userId, CancellationToken cancellationToken = default);

    Task<EntryHistory<HabitEntryDto>> GetHistoryAsync(string userId, int page, CancellationToken cancellationToken = default);

    Task<HabitEntryDto?> GetEntryAsync(string userId, int id, CancellationToken cancellationToken = default);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. Valide la commande côté service avant toute écriture ; renvoie les erreurs par champ.</summary>
    Task<SaveResult<HabitEntrySaveResult>> SaveAsync(string userId, SaveHabitEntryCommand command, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string userId, int id, CancellationToken cancellationToken = default);
}
