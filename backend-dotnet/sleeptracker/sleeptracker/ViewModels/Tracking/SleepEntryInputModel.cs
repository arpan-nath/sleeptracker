// ViewModels/Tracking/SleepEntryInputModel.cs — champs du formulaire « nuit de sommeil »
// Mêmes noms que l'entité SleepEntry. Les messages sont des clés de SharedResource.{fr,en,es}.resx.
using sleeptracker.Services.Validation;
using System.ComponentModel.DataAnnotations;

namespace sleeptracker.Models.ViewModels.Tracking;

public class SleepEntryInputModel
{
    // Bornes maximales reprises du template (endormissement 0-300 min, 0-20 réveils, notes 1000 caractères) :
    // la base n'impose que « >= 0 ». À confirmer avec l'équipe.
    public const int MaxSleepOnsetMinutes = EntryLimits.MaxSleepOnsetMinutes;
    public const int MaxAwakenings = EntryLimits.MaxAwakenings;
    public const int MaxNotesLength = EntryLimits.MaxNotesLength;

    /// <summary>Vide pour une nouvelle entrée, renseigné pour une modification.</summary>
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the date of the night.")]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Enter your bedtime.")]
    public TimeOnly? Bedtime { get; set; }

    [Required(ErrorMessage = "Enter your wake-up time.")]
    public TimeOnly? WakeTime { get; set; }

    [Required(ErrorMessage = "Enter how long it took you to fall asleep, between 0 and 300 minutes.")]
    [Range(0, MaxSleepOnsetMinutes, ErrorMessage = "Enter how long it took you to fall asleep, between 0 and 300 minutes.")]
    public int? SleepOnsetMinutes { get; set; }

    [Required(ErrorMessage = "Enter the number of awakenings, between 0 and 20.")]
    [Range(0, MaxAwakenings, ErrorMessage = "Enter the number of awakenings, between 0 and 20.")]
    public int? Awakenings { get; set; }

    [Required(ErrorMessage = "Rate your sleep quality from 1 to 10.")]
    [Range(EntryLimits.MinRating, EntryLimits.MaxRating, ErrorMessage = "Rate your sleep quality from 1 to 10.")]
    public int? QualityRating { get; set; }

    [Required(ErrorMessage = "Rate how rested you felt from 1 to 10.")]
    [Range(EntryLimits.MinRating, EntryLimits.MaxRating, ErrorMessage = "Rate how rested you felt from 1 to 10.")]
    public int? RefreshmentRating { get; set; }

    [StringLength(MaxNotesLength, ErrorMessage = "Notes cannot exceed 1000 characters.")]
    public string? Notes { get; set; }
}
