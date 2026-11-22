// Models/ViewModels/Habits/HabitMappings.cs — conversions entre le service des habitudes et les ViewModels.
using sleeptracker.Models;
using sleeptracker.Services;

namespace sleeptracker.Models.ViewModels.Habits;

public static class HabitMappings
{
    public static HabitEntryViewModel ToViewModel(this HabitDay day) => new()
    {
        Id = day.Entry.Id,
        Date = day.Entry.Date,
        CaffeineLastTime = day.Entry.CaffeineLastTime,
        AlcoholDrinks = day.Entry.AlcoholDrinks,
        ScreenMinutesBeforeBed = day.Entry.ScreenMinutesBeforeBed,
        ExerciseMinutes = day.Entry.ExerciseMinutes,
        StressLevel = day.Entry.StressLevel,
        NapMinutes = day.Entry.NapMinutes,
        Notes = day.Entry.Notes,
        HabitScore = day.HabitScore
    };

    /// <summary>Formulaire prérempli pour modifier une journée existante.</summary>
    public static HabitEntryInputModel ToInputModel(this HabitEntry entry) => new()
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
