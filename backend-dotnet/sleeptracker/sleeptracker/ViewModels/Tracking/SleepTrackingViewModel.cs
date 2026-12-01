// ViewModels/Tracking/SleepTrackingViewModel.cs — page Tracking/Index
namespace sleeptracker.Models.ViewModels.Tracking;

public class SleepTrackingViewModel
{
    public SleepEntryInputModel Form { get; init; } = new();

    /// <summary>Aperçu de la durée réelle pour les valeurs du formulaire ; null s'il manque le coucher ou le lever.</summary>
    public SleepDurationViewModel? Duration { get; init; }

    /// <summary>Nuits de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    public IReadOnlyList<SleepEntryViewModel> Entries { get; init; } = [];

    /// <summary>Nuit la plus récente dont le score est calculé ; null s'il n'y en a aucune.</summary>
    public SleepEntryViewModel? LatestScored { get; init; }

    /// <summary>
    /// « Aujourd'hui » dans le fuseau de l'utilisateur (AppUser.Timezone, repli sur UTC), calculé une fois par requête :
    /// date proposée par défaut, attribut max du champ date et refus d'une date future côté serveur.
    /// </summary>
    public DateOnly Today { get; init; }

    public bool IsEditing => Form.Id is not null;

    /// <summary>Saisie en langage naturel (#58) ; null en modification ou sans fournisseur d'IA.</summary>
    public NaturalEntryViewModel? Natural { get; init; }
}
