// DTOs/Habits/HabitEntryRequest.cs — corps JSON de POST /api/habit-entries et PUT /api/habit-entries/{id}.
// L'identifiant vient de l'URL, jamais du corps. Les bornes sont vérifiées par IHabitService (422).
using System.ComponentModel.DataAnnotations;
using sleeptracker.Services.Localization;

namespace sleeptracker.DTOs.Habits;

public sealed record HabitEntryRequest
{
    /// <summary>Date de la journée (AAAA-MM-JJ).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public DateOnly? Date { get; init; }

    /// <summary>Heure de la dernière caféine (HH:mm:ss) ; absente ou null = pas de caféine ce jour-là.</summary>
    public TimeOnly? CaffeineLastTime { get; init; }

    /// <summary>Verres d'alcool (0-20).</summary>
    public int AlcoholDrinks { get; init; }

    /// <summary>Minutes d'écran avant le coucher (0-600).</summary>
    public int ScreenMinutesBeforeBed { get; init; }

    /// <summary>Minutes d'activité physique (0-600).</summary>
    public int ExerciseMinutes { get; init; }

    /// <summary>Niveau de stress (1-10).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public int? StressLevel { get; init; }

    /// <summary>Minutes de sieste (0-300).</summary>
    public int NapMinutes { get; init; }

    /// <summary>Notes libres (1000 caractères au plus).</summary>
    public string? Notes { get; init; }

    // Appelé après la validation du modèle : les champs obligatoires sont présents.
    public SaveHabitEntryCommand ToCommand(int? id) => new(
        id, Date!.Value, CaffeineLastTime, AlcoholDrinks, ScreenMinutesBeforeBed, ExerciseMinutes,
        StressLevel!.Value, NapMinutes, Notes);
}
