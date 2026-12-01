// DTOs/Sleep/NaturalEntryDto.cs — saisie en langage naturel (#58) : GET et POST /api/natural-entry.
// La proposition ne contient que des champs existants du formulaire de saisie (sans les notes) ; null = non compris.
namespace sleeptracker.DTOs.Sleep;

/// <summary>Corps de POST /api/natural-entry.</summary>
public sealed record NaturalEntryRequest
{
    /// <summary>Phrase décrivant la nuit (300 caractères au plus).</summary>
    public string? Sentence { get; init; }
}

/// <summary>GET /api/natural-entry : zone de saisie affichée seulement si l'analyse est possible.</summary>
public sealed record NaturalEntryStatusDto(bool Available, int MaxLength);

/// <summary>Proposition à vérifier avant l'enregistrement normal (POST /api/sleep-entries).</summary>
public sealed record NaturalEntryDto
{
    /// <summary>Date du réveil (AAAA-MM-JJ).</summary>
    public DateOnly? Date { get; init; }

    /// <summary>« 23:30:00 »</summary>
    public TimeOnly? Bedtime { get; init; }

    public TimeOnly? WakeTime { get; init; }

    public int? SleepOnsetMinutes { get; init; }

    public int? Awakenings { get; init; }

    public int? QualityRating { get; init; }

    public int? RefreshmentRating { get; init; }

    /// <summary>Vrai pour la proposition de démonstration, sans IA (développement et tests).</summary>
    public bool IsDemo { get; init; }
}
