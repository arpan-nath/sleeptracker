// ViewModels/Habits/HabitEntryInputModel.cs — champs du formulaire « habitudes d'une journée »
// Mêmes noms que l'entité HabitEntry. Les messages sont des clés de SharedResource.{fr,en,es}.resx.
using sleeptracker.Services.Validation;
using System.ComponentModel.DataAnnotations;

namespace sleeptracker.Models.ViewModels.Habits;

public class HabitEntryInputModel
{
    // Bornes reprises du template habitudes/ (la base n'impose que « >= 0 » et le stress 1-10).
    public const int MaxAlcoholDrinks = EntryLimits.MaxAlcoholDrinks;
    public const int MaxScreenMinutes = EntryLimits.MaxScreenMinutes;
    public const int MaxExerciseMinutes = EntryLimits.MaxExerciseMinutes;
    public const int MaxNapMinutes = EntryLimits.MaxNapMinutes;
    public const int MaxNotesLength = EntryLimits.MaxNotesLength;

    /// <summary>Vide pour une nouvelle entrée, renseigné pour une modification.</summary>
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the date of the day.")]
    public DateOnly? Date { get; set; }

    /// <summary>Heure de la dernière caféine ; vide = pas de caféine ce jour-là.</summary>
    public TimeOnly? CaffeineLastTime { get; set; }

    [Required(ErrorMessage = "Enter the number of alcoholic drinks, between 0 and 20.")]
    [Range(0, MaxAlcoholDrinks, ErrorMessage = "Enter the number of alcoholic drinks, between 0 and 20.")]
    public int? AlcoholDrinks { get; set; }

    [Required(ErrorMessage = "Enter your screen time before bed, between 0 and 600 minutes.")]
    [Range(0, MaxScreenMinutes, ErrorMessage = "Enter your screen time before bed, between 0 and 600 minutes.")]
    public int? ScreenMinutesBeforeBed { get; set; }

    [Required(ErrorMessage = "Enter your exercise time, between 0 and 600 minutes.")]
    [Range(0, MaxExerciseMinutes, ErrorMessage = "Enter your exercise time, between 0 and 600 minutes.")]
    public int? ExerciseMinutes { get; set; }

    [Required(ErrorMessage = "Rate your stress level from 1 to 10.")]
    [Range(EntryLimits.MinRating, EntryLimits.MaxRating, ErrorMessage = "Rate your stress level from 1 to 10.")]
    public int? StressLevel { get; set; }

    [Required(ErrorMessage = "Enter your nap time, between 0 and 300 minutes.")]
    [Range(0, MaxNapMinutes, ErrorMessage = "Enter your nap time, between 0 and 300 minutes.")]
    public int? NapMinutes { get; set; }

    [StringLength(MaxNotesLength, ErrorMessage = "Notes cannot exceed 1000 characters.")]
    public string? Notes { get; set; }
}
