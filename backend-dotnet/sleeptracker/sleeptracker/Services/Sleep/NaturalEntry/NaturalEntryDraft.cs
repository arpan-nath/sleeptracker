// Services/Sleep/NaturalEntry/NaturalEntryDraft.cs — saisie en langage naturel (#58) : valeurs lues dans la phrase.
// NaturalEntryCandidate = valeurs brutes renvoyées par l'analyseur (IA ou démonstration), jamais utilisées telles quelles.
// NaturalEntryDraft = valeurs vérifiées par NaturalEntryValidator : seulement des champs existants du formulaire de
// saisie, chacun dans ses bornes ou null. Rien n'est enregistré : l'utilisateur vérifie puis enregistre lui-même.
namespace sleeptracker.Services.Sleep.NaturalEntry;

/// <summary>Valeurs brutes de l'analyseur ; une valeur absente, illisible ou hors bornes deviendra null.</summary>
public sealed record NaturalEntryCandidate(
    string? Date = null,
    string? Bedtime = null,
    string? WakeTime = null,
    int? SleepOnsetMinutes = null,
    int? Awakenings = null,
    int? QualityRating = null,
    int? RefreshmentRating = null);

/// <summary>Proposition vérifiée ; null = champ non compris, laissé vide dans le formulaire.</summary>
public sealed record NaturalEntryDraft(
    DateOnly? Date,
    TimeOnly? Bedtime,
    TimeOnly? WakeTime,
    int? SleepOnsetMinutes,
    int? Awakenings,
    int? QualityRating,
    int? RefreshmentRating)
{
    /// <summary>Vrai si au moins une valeur de la nuit a été comprise (la date seule ne suffit pas).</summary>
    public bool HasValues => Bedtime is not null || WakeTime is not null || SleepOnsetMinutes is not null
        || Awakenings is not null || QualityRating is not null || RefreshmentRating is not null;
}

public enum NaturalEntryStatus
{
    /// <summary>Proposition prête à vérifier.</summary>
    Proposed,
    /// <summary>Phrase analysée, mais aucune valeur de la nuit n'a été comprise.</summary>
    NothingFound,
    Empty,
    TooLong,
    /// <summary>Aucun fournisseur d'IA configuré (hors développement et tests).</summary>
    Unavailable,
    /// <summary>Trop de demandes de cet utilisateur, ou analyse déjà en cours.</summary>
    Limited,
    /// <summary>Panne, délai dépassé ou réponse inexploitable de l'IA.</summary>
    Failed
}

public sealed record NaturalEntryResult(NaturalEntryStatus Status, NaturalEntryDraft? Draft = null, bool IsDemo = false);
