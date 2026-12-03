// DTOs/Sleep/ExpressEntryDto.cs — saisie express (« comme hier », #52) : la nuit à enregistrer et celle de la veille
namespace sleeptracker.DTOs.Sleep;

/// <param name="Date">Date du réveil de la nuit à enregistrer.</param>
/// <param name="PreviousNight">Nuit de la veille (Date − 1 jour), dont les valeurs sont reprises ; null s'il n'y en a pas.</param>
/// <param name="AlreadyRecorded">Vrai si une nuit est déjà enregistrée à cette date : rien à saisir.</param>
public sealed record ExpressEntryDto(DateOnly Date, SleepEntryDto? PreviousNight, bool AlreadyRecorded)
{
    /// <summary>
    /// Valeurs de la veille pour <see cref="Date"/> (carte « Comme hier ? » et formulaire prérempli). Les notes ne sont pas
    /// reprises : elles décrivent une nuit précise. À n'appeler que si <see cref="PreviousNight"/> est renseignée.
    /// </summary>
    public SaveSleepEntryCommand ToCommand() => PreviousNight is { } previous
        ? new(null, Date, previous.Bedtime, previous.WakeTime, previous.SleepOnsetMinutes, previous.Awakenings,
            previous.QualityRating, previous.RefreshmentRating, Notes: null)
        : throw new InvalidOperationException("Saisie express sans nuit la veille : rien à reprendre.");
}
