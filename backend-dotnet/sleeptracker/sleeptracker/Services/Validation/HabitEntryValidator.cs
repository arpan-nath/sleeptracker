using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Services.Validation;

public static class HabitEntryValidator
{
    public static IReadOnlyList<FieldError> Validate(SaveHabitEntryCommand command, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(command);
        var errors = new List<FieldError>();
        EntryValidation.Common(errors, command.Date, today, command.Notes);
        EntryValidation.Range(errors, nameof(command.AlcoholDrinks), command.AlcoholDrinks, 0,
            EntryLimits.MaxAlcoholDrinks, "Enter the number of alcoholic drinks, between 0 and 20.");
        EntryValidation.Range(errors, nameof(command.ScreenMinutesBeforeBed), command.ScreenMinutesBeforeBed, 0,
            EntryLimits.MaxScreenMinutes, "Enter your screen time before bed, between 0 and 600 minutes.");
        EntryValidation.Range(errors, nameof(command.ExerciseMinutes), command.ExerciseMinutes, 0,
            EntryLimits.MaxExerciseMinutes, "Enter your exercise time, between 0 and 600 minutes.");
        EntryValidation.Range(errors, nameof(command.StressLevel), command.StressLevel, EntryLimits.MinRating,
            EntryLimits.MaxRating, "Rate your stress level from 1 to 10.");
        EntryValidation.Range(errors, nameof(command.NapMinutes), command.NapMinutes, 0,
            EntryLimits.MaxNapMinutes, "Enter your nap time, between 0 and 300 minutes.");
        return errors.AsReadOnly();
    }
}
