// DTOs/Sleep/SleepEntryRequest.cs — corps JSON de POST /api/sleep-entries et PUT /api/sleep-entries/{id}.
// L'identifiant vient de l'URL, jamais du corps. Les champs obligatoires absents donnent 400 ; les bornes et la durée
// sont vérifiées par ISleepTrackingService (422).
using System.ComponentModel.DataAnnotations;
using sleeptracker.Services.Localization;

namespace sleeptracker.DTOs.Sleep;

public sealed record SleepEntryRequest
{
    /// <summary>Date du réveil (AAAA-MM-JJ).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public DateOnly? Date { get; init; }

    /// <summary>Heure du coucher (HH:mm:ss).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public TimeOnly? Bedtime { get; init; }

    /// <summary>Heure du lever (HH:mm:ss).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public TimeOnly? WakeTime { get; init; }

    /// <summary>Minutes pour s'endormir (0-300).</summary>
    public int SleepOnsetMinutes { get; init; }

    /// <summary>Réveils nocturnes (0-20).</summary>
    public int Awakenings { get; init; }

    /// <summary>Qualité ressentie (1-10).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public int? QualityRating { get; init; }

    /// <summary>Sensation de repos (1-10).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public int? RefreshmentRating { get; init; }

    /// <summary>Notes libres (1000 caractères au plus).</summary>
    public string? Notes { get; init; }

    // Appelé après la validation du modèle : les champs obligatoires sont présents.
    public SaveSleepEntryCommand ToCommand(int? id) => new(
        id, Date!.Value, Bedtime!.Value, WakeTime!.Value, SleepOnsetMinutes, Awakenings,
        QualityRating!.Value, RefreshmentRating!.Value, Notes);
}
