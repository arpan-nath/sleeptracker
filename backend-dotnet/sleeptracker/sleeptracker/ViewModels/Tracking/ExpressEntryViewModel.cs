// ViewModels/Tracking/ExpressEntryViewModel.cs — carte « Comme hier ? » de Tracking/Index (saisie express, #52)
namespace sleeptracker.Models.ViewModels.Tracking;

public class ExpressEntryViewModel
{
    /// <summary>Date du réveil de la nuit à enregistrer (aujourd'hui dans le fuseau de l'utilisateur).</summary>
    public DateOnly Date { get; init; }

    /// <summary>Nuit de la veille, dont les valeurs sont reprises ; null s'il n'y en a pas.</summary>
    public SleepEntryViewModel? PreviousNight { get; init; }
}
