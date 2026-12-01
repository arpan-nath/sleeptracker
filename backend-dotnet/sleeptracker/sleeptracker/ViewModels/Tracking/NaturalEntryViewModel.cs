// ViewModels/Tracking/NaturalEntryViewModel.cs — zone « Décrivez votre nuit en une phrase » (#58), au-dessus du
// formulaire d'une nouvelle nuit. Affichée seulement si un fournisseur d'IA (ou la démonstration) est disponible.
using sleeptracker.Services.Sleep.NaturalEntry;

namespace sleeptracker.Models.ViewModels.Tracking;

public sealed class NaturalEntryViewModel
{
    public const int MaxSentenceLength = NaturalEntryValidator.MaxSentenceLength;

    /// <summary>Phrase envoyée, réaffichée après l'analyse.</summary>
    public string? Sentence { get; init; }

    /// <summary>Null tant qu'aucune phrase n'a été envoyée.</summary>
    public NaturalEntryStatus? Status { get; init; }

    public bool IsDemo { get; init; }

    /// <summary>Clés (texte anglais) des libellés des champs restés vides après la proposition.</summary>
    public IReadOnlyList<string> MissingFields { get; init; } = [];

    public bool IsProposed => Status == NaturalEntryStatus.Proposed;

    /// <summary>Message d'erreur (clé de SharedResource) ; null pour une proposition ou avant l'envoi.</summary>
    public string? ErrorKey => Status switch
    {
        NaturalEntryStatus.Empty => "Write a sentence describing your night.",
        NaturalEntryStatus.TooLong => "Your sentence cannot exceed 300 characters.",
        NaturalEntryStatus.NothingFound => "No value could be read from this sentence. Rephrase it or fill in the form directly.",
        NaturalEntryStatus.Limited => "Too many requests. Wait a few minutes, then try again.",
        NaturalEntryStatus.Unavailable => "Sentence entry is not available at the moment. Fill in the form directly.",
        NaturalEntryStatus.Failed => "The sentence could not be analyzed. Try again or fill in the form directly.",
        _ => null
    };

    /// <summary>Libellés des champs vides du formulaire prérempli (mêmes clés que les libellés de la vue).</summary>
    public static IReadOnlyList<string> Missing(SleepEntryInputModel form)
    {
        var missing = new List<string>();
        if (form.Date is null) missing.Add("Date");
        if (form.Bedtime is null) missing.Add("Bedtime");
        if (form.WakeTime is null) missing.Add("Wake-up time");
        if (form.SleepOnsetMinutes is null) missing.Add("Time to fall asleep (min)");
        if (form.Awakenings is null) missing.Add("Number of awakenings");
        if (form.QualityRating is null) missing.Add("Sleep quality");
        if (form.RefreshmentRating is null) missing.Add("Feeling on waking");
        return missing;
    }
}
