namespace sleeptracker.DTOs.Sleep;

public enum SleepEntrySaveResult
{
    Saved,
    /// <summary>Une autre entrée existe déjà pour cette date (index unique UserId + Date).</summary>
    DuplicateDate,
    /// <summary>L'endormissement et les réveils dépassent le temps passé au lit.</summary>
    InvalidDuration,
    NotFound,
    InvalidInput,
    /// <summary>Saisie express : aucune nuit n'est enregistrée la veille, il n'y a rien à reprendre.</summary>
    NoPreviousNight
}
