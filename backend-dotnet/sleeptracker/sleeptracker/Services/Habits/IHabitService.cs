// Services/Habits/IHabitService.cs — suivi des habitudes de vie (une entrée par jour et par utilisateur)
using sleeptracker.Models.ViewModels.Habits;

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
    /// <summary>Journées de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<HabitEntryViewModel>> GetEntriesAsync(string userId);

    Task<HabitEntryViewModel?> GetEntryAsync(string userId, int id);

    /// <summary>Crée l'entrée (Id vide) ou la modifie. Le modèle est supposé déjà validé.</summary>
    Task<HabitEntrySaveResult> SaveAsync(string userId, HabitEntryInputModel input);

    Task<bool> DeleteAsync(string userId, int id);
}
