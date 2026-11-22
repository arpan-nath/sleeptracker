// ViewModels/Tracking/TrackingMappings.cs — conversions entre les DTO du suivi du sommeil et les ViewModels de Tracking/Index.
// Aucun calcul ici : durées et score viennent du service ; la mise en forme reste dans les vues (DurationText).
using sleeptracker.DTOs.Sleep;

namespace sleeptracker.Models.ViewModels.Tracking;

public static class TrackingMappings
{
    public static SleepEntryViewModel ToViewModel(this SleepEntryDto entry) => new()
    {
        Id = entry.Id,
        Date = entry.Date,
        Bedtime = entry.Bedtime,
        WakeTime = entry.WakeTime,
        SleepOnsetMinutes = entry.SleepOnsetMinutes,
        Awakenings = entry.Awakenings,
        QualityRating = entry.QualityRating,
        RefreshmentRating = entry.RefreshmentRating,
        Notes = entry.Notes,
        ActualSleepMinutes = entry.ActualSleepMinutes,
        TotalScore = entry.TotalScore
    };

    /// <summary>Formulaire prérempli pour modifier une nuit existante.</summary>
    public static SleepEntryInputModel ToInputModel(this SleepEntryDto entry) => new()
    {
        Id = entry.Id,
        Date = entry.Date,
        Bedtime = entry.Bedtime,
        WakeTime = entry.WakeTime,
        SleepOnsetMinutes = entry.SleepOnsetMinutes,
        Awakenings = entry.Awakenings,
        QualityRating = entry.QualityRating,
        RefreshmentRating = entry.RefreshmentRating,
        Notes = entry.Notes
    };

    /// <summary>À n'appeler qu'avec un formulaire valide (ModelState.IsValid) : les champs requis sont renseignés.</summary>
    public static SaveSleepEntryCommand ToCommand(this SleepEntryInputModel form) => new(
        form.Id,
        form.Date!.Value,
        form.Bedtime!.Value,
        form.WakeTime!.Value,
        form.SleepOnsetMinutes!.Value,
        form.Awakenings!.Value,
        form.QualityRating!.Value,
        form.RefreshmentRating!.Value,
        form.Notes);

    /// <summary>La vue a besoin de plus que le DTO : validité et « estimation » tant que des champs manquent.</summary>
    public static SleepDurationViewModel ToViewModel(this SleepDurationDto duration, bool isEstimate) => new()
    {
        TimeInBedMinutes = duration.TimeInBedMinutes,
        SleepOnsetMinutes = duration.SleepOnsetMinutes,
        Awakenings = duration.Awakenings,
        MinutesPerAwakening = duration.MinutesPerAwakening,
        ActualSleepMinutes = duration.ActualSleepMinutes,
        TargetMinutes = duration.TargetMinutes,
        GapMinutes = duration.GapMinutes,
        IsEstimate = isEstimate
    };
}
