// ViewModels/Habits/HabitMappings.cs — conversions entre les DTO des habitudes et les ViewModels de Tracking/Habits.
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Models.ViewModels.Habits;

public static class HabitMappings
{
    public static HabitEntryViewModel ToViewModel(this HabitEntryDto entry) => new()
    {
        Id = entry.Id,
        Date = entry.Date,
        RecordedTimeZoneId = entry.RecordedTimeZoneId,
        CaffeineLastTime = entry.CaffeineLastTime,
        DisplayCaffeineLastTime = entry.DisplayCaffeineLastTime,
        AlcoholDrinks = entry.AlcoholDrinks,
        ScreenMinutesBeforeBed = entry.ScreenMinutesBeforeBed,
        ExerciseMinutes = entry.ExerciseMinutes,
        StressLevel = entry.StressLevel,
        NapMinutes = entry.NapMinutes,
        Notes = entry.Notes,
        HabitScore = entry.HabitScore
    };

    /// <summary>Formulaire prérempli pour modifier une journée existante.</summary>
    public static HabitEntryInputModel ToInputModel(this HabitEntryDto entry) => new()
    {
        Id = entry.Id,
        Date = entry.Date,
        CaffeineLastTime = entry.CaffeineLastTime,
        AlcoholDrinks = entry.AlcoholDrinks,
        ScreenMinutesBeforeBed = entry.ScreenMinutesBeforeBed,
        ExerciseMinutes = entry.ExerciseMinutes,
        StressLevel = entry.StressLevel,
        NapMinutes = entry.NapMinutes,
        Notes = entry.Notes
    };

    /// <summary>À n'appeler qu'avec un formulaire valide (ModelState.IsValid) : les champs requis sont renseignés.</summary>
    public static SaveHabitEntryCommand ToCommand(this HabitEntryInputModel form) => new(
        form.Id,
        form.Date!.Value,
        form.CaffeineLastTime,
        form.AlcoholDrinks!.Value,
        form.ScreenMinutesBeforeBed!.Value,
        form.ExerciseMinutes!.Value,
        form.StressLevel!.Value,
        form.NapMinutes!.Value,
        form.Notes);
}
