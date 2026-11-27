namespace sleeptracker.DTOs.Habits;

public enum HabitEntrySaveResult
{
    Saved,
    /// <summary>Une autre entrée existe déjà pour cette date (index unique UserId + Date).</summary>
    DuplicateDate,
    NotFound,
    InvalidInput
}
