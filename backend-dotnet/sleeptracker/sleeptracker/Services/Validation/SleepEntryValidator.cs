using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Sleep;

namespace sleeptracker.Services.Validation;

public static class SleepEntryValidator
{
    public static IReadOnlyList<FieldError> Validate(SaveSleepEntryCommand command, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(command);
        var errors = new List<FieldError>();
        EntryValidation.Common(errors, command.Date, today, command.Notes);
        EntryValidation.Range(errors, nameof(command.SleepOnsetMinutes), command.SleepOnsetMinutes, 0,
            EntryLimits.MaxSleepOnsetMinutes, "Enter how long it took you to fall asleep, between 0 and 300 minutes.");
        EntryValidation.Range(errors, nameof(command.Awakenings), command.Awakenings, 0,
            EntryLimits.MaxAwakenings, "Enter the number of awakenings, between 0 and 20.");
        EntryValidation.Range(errors, nameof(command.QualityRating), command.QualityRating, EntryLimits.MinRating,
            EntryLimits.MaxRating, "Rate your sleep quality from 1 to 10.");
        EntryValidation.Range(errors, nameof(command.RefreshmentRating), command.RefreshmentRating, EntryLimits.MinRating,
            EntryLimits.MaxRating, "Rate how rested you felt from 1 to 10.");
        // Vérifier les bornes avant l'arithmétique (évite aussi un débordement avec int.MaxValue).
        if (command.SleepOnsetMinutes is >= 0 and <= EntryLimits.MaxSleepOnsetMinutes
            && command.Awakenings is >= 0 and <= EntryLimits.MaxAwakenings
            && SleepDurationRules.ActualSleepMinutes(command.Bedtime, command.WakeTime,
                command.SleepOnsetMinutes, command.Awakenings) <= 0)
            errors.Add(new(nameof(command.SleepOnsetMinutes), "invalid_duration",
                "These values leave no sleep time. Check your bedtime, wake-up time, time to fall asleep and awakenings."));
        return errors.AsReadOnly();
    }
}
