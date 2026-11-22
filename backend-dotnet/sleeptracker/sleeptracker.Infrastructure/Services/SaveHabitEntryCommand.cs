// Services/SaveHabitEntryCommand.cs — valeurs d'une journée d'habitudes à créer ou modifier, déjà validées par l'appelant.
namespace sleeptracker.Services;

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
