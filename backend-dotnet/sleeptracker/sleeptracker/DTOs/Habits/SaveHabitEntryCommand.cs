// DTOs/Habits/SaveHabitEntryCommand.cs — journée d'habitudes à créer ou modifier, reçue par IHabitService.SaveAsync
namespace sleeptracker.DTOs.Habits;

/// <summary>Valeurs validées par le service avant toute écriture.</summary>
/// <param name="Id">Null pour une nouvelle journée, renseigné pour une modification.</param>
/// <param name="CaffeineLastTime">Heure de la dernière caféine ; null = pas de caféine ce jour-là.</param>
public sealed record SaveHabitEntryCommand(
    int? Id,
    DateOnly Date,
    TimeOnly? CaffeineLastTime,
    int AlcoholDrinks,
    int ScreenMinutesBeforeBed,
    int ExerciseMinutes,
    int StressLevel,
    int NapMinutes,
    string? Notes);
