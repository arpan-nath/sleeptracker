// ViewModels/Habits/HabitsViewModel.cs — page Tracking/Habits
using sleeptracker.DTOs.Habits;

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

    /// <summary>Liens habitudes → score des 90 derniers jours (évolution #55).</summary>
    public HabitLinksDto? Links { get; init; }

    /// <summary>Formulation sans IA des liens ; null sans habitude comparable.</summary>
    public string? LinksText { get; init; }

    /// <summary>La formulation par l'IA (ou la démonstration) peut être demandée par habits.js.</summary>
    public bool CanFormulateLinks { get; init; }

    public bool IsEditing => Form.Id is not null;
}
