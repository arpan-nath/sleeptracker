// Models/ViewModels/Tracking/SleepDurationViewModel.cs — aperçu « Durée réelle » du formulaire
namespace sleeptracker.Models.ViewModels.Tracking;

/// <summary>Résultat du calcul fait par le service : la vue ne fait qu'afficher ces valeurs.</summary>
public class SleepDurationViewModel
{
    /// <summary>Temps au lit : lever − coucher.</summary>
    public int TimeInBedMinutes { get; init; }
    public int SleepOnsetMinutes { get; init; }
    public int Awakenings { get; init; }
    /// <summary>Minutes retirées par réveil.</summary>
    public int MinutesPerAwakening { get; init; }
    /// <summary>Durée réelle ; 0 ou moins si les valeurs saisies sont incohérentes.</summary>
    public int ActualSleepMinutes { get; init; }
    /// <summary>Objectif de l'utilisateur (AppUser.TargetSleepHours), en minutes.</summary>
    public int TargetMinutes { get; init; }
    /// <summary>Durée réelle − objectif (négatif = sous l'objectif).</summary>
    public int GapMinutes { get; init; }

    public bool IsValid => ActualSleepMinutes > 0;

    /// <summary>Vrai tant que l'endormissement ou les réveils ne sont pas saisis : la durée affichée est une estimation.</summary>
    public bool IsEstimate { get; set; }
}
