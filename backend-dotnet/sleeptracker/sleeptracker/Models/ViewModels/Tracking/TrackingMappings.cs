// Models/ViewModels/Tracking/TrackingMappings.cs — conversions entre le service de suivi du sommeil et les ViewModels.
// Aucun calcul ici : les durées et le score viennent du service, la mise en forme reste dans les vues (DurationText).
using sleeptracker.Models;
using sleeptracker.Services;

namespace sleeptracker.Models.ViewModels.Tracking;

public static class TrackingMappings
{
    public static SleepEntryViewModel ToViewModel(this SleepNight night) => new()
    {
        Id = night.Entry.Id,
        Date = night.Entry.Date,
        Bedtime = night.Entry.Bedtime,
        WakeTime = night.Entry.WakeTime,
        SleepOnsetMinutes = night.Entry.SleepOnsetMinutes,
        Awakenings = night.Entry.Awakenings,
        QualityRating = night.Entry.QualityRating,
        RefreshmentRating = night.Entry.RefreshmentRating,
        Notes = night.Entry.Notes,
        ActualSleepMinutes = night.ActualSleepMinutes,
        TotalScore = night.TotalScore
    };

    /// <summary>Formulaire prérempli pour modifier une nuit existante.</summary>
    public static SleepEntryInputModel ToInputModel(this SleepEntry entry) => new()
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

    public static SleepDurationViewModel ToViewModel(this SleepDuration duration, bool isEstimate) => new()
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
