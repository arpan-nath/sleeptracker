using sleeptracker.DTOs.Common;

namespace sleeptracker.Services.Validation;

// Bornes existantes des formulaires, désormais partagées avec les services.
public static class EntryLimits
{
    public const int MaxSleepOnsetMinutes = 300;
    public const int MaxAwakenings = 20;
    public const int MinRating = 1;
    public const int MaxRating = 10;
    public const int MaxNotesLength = 1000;
    public const int MaxAlcoholDrinks = 20;
    public const int MaxScreenMinutes = 600;
    public const int MaxExerciseMinutes = 600;
    public const int MaxNapMinutes = 300;
}

internal static class EntryValidation
{
    public static void Range(List<FieldError> errors, string field, int value, int min, int max, string message)
    {
        if (value < min || value > max) errors.Add(new(field, "out_of_range", message));
    }

    public static void Common(List<FieldError> errors, DateOnly date, DateOnly today, string? notes)
    {
        if (date > today) errors.Add(new("Date", "future_date", "The date cannot be in the future."));
        if (notes?.Length > EntryLimits.MaxNotesLength)
            errors.Add(new("Notes", "too_long", "Notes cannot exceed 1000 characters."));
    }
}
