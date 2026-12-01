// DTOs/Sleep/ExpressEntryRequest.cs — corps JSON de POST /api/sleep-entries/like-yesterday (saisie express, #52)
using System.ComponentModel.DataAnnotations;
using sleeptracker.Services.Localization;

namespace sleeptracker.DTOs.Sleep;

public sealed record ExpressEntryRequest
{
    /// <summary>Date du réveil de la nuit à enregistrer (AAAA-MM-JJ) ; les valeurs viennent de la nuit de la veille.</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public DateOnly? Date { get; init; }
}
