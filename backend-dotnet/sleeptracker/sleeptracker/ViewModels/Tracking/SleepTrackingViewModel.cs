// ViewModels/Tracking/SleepTrackingViewModel.cs — page Tracking/Index
using sleeptracker.DTOs.Common;

namespace sleeptracker.Models.ViewModels.Tracking;

public class SleepTrackingViewModel
{
    public SleepEntryInputModel Form { get; init; } = new();

    /// <summary>Aperçu de la durée réelle pour les valeurs du formulaire ; null s'il manque le coucher ou le lever.</summary>
    public SleepDurationViewModel? Duration { get; init; }

    /// <summary>Nuits de la page courante, de la plus récente à la plus ancienne.</summary>
    public IReadOnlyList<SleepEntryViewModel> Entries { get; init; } = [];

    public HistoryPage History { get; init; } = HistoryPage.From(1, 0);

    public SleepEntryViewModel? EditedEntry { get; init; }

    /// <summary>Nuit la plus récente dont le score est calculé ; null s'il n'y en a aucune.</summary>
    public SleepEntryViewModel? LatestScored { get; init; }

    /// <summary>
    /// « Aujourd'hui » dans le fuseau de l'utilisateur (AppUser.Timezone, repli sur UTC), calculé une fois par requête :
    /// date proposée par défaut, attribut max du champ date et refus d'une date future côté serveur.
    /// </summary>
    public DateOnly Today { get; init; }

    /// <summary>
    /// Saisie express (« comme hier ») ; null quand elle n'est pas proposée : modification d'une nuit, nuit du jour déjà
    /// enregistrée ou formulaire déjà prérempli.
    /// </summary>
    public ExpressEntryViewModel? Express { get; init; }

    /// <summary>Date de la nuit dont les valeurs ont prérempli le formulaire (« Ajuster avant d'enregistrer ») ; null sinon.</summary>
    public DateOnly? PrefilledFrom { get; init; }

    public bool IsEditing => Form.Id is not null;
}
