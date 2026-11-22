// Models/ViewModels/Habits/HabitsViewModel.cs — page Tracking/Habits
namespace sleeptracker.Models.ViewModels.Habits;

public class HabitsViewModel
{
    public HabitEntryInputModel Form { get; init; } = new();

    /// <summary>Journées de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    public IReadOnlyList<HabitEntryViewModel> Entries { get; init; } = [];

    /// <summary>Journée la plus récente dont le score d'habitudes est calculé ; null s'il n'y en a aucune.</summary>
    public HabitEntryViewModel? LatestScored { get; init; }

    /// <summary>« Aujourd'hui » dans le fuseau de l'utilisateur (date maximale du formulaire).</summary>
    public DateOnly Today { get; init; }

    public bool IsEditing => Form.Id is not null;
}
