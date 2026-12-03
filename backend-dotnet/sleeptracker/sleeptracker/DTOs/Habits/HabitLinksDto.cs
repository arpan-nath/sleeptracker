// DTOs/Habits/HabitLinksDto.cs — liens habitudes → score (évolution #55) : moyennes du Score de Sommeil les jours
// avec et sans chaque habitude, calculées en C# par HabitScoreLinks. Association observée, jamais une cause.
namespace sleeptracker.DTOs.Habits;

/// <summary>Sens de l'écart entre les jours avec et sans l'habitude.</summary>
public static class HabitLinkStatus
{
    /// <summary>Score moyen plus haut les jours avec l'habitude (écart ≥ seuil).</summary>
    public const string Higher = "higher";
    /// <summary>Score moyen plus bas les jours avec l'habitude (écart ≥ seuil).</summary>
    public const string Lower = "lower";
    /// <summary>Écart sous le seuil : pas de différence nette.</summary>
    public const string Similar = "similar";
    /// <summary>Pas assez de nuits d'un côté ou de l'autre : aucune moyenne n'est donnée.</summary>
    public const string Insufficient = "insufficient";
}

/// <param name="Key">Identifiant stable : late-caffeine, alcohol, screens, exercise, high-stress, long-nap.</param>
/// <param name="Threshold">Seuil de l'habitude, en texte invariant : « 14:00 » (caféine) ou un nombre (minutes, verres, niveau).</param>
/// <param name="NightsWith">Nuits notées dont la journée d'habitudes de la veille présente l'habitude.</param>
/// <param name="NightsWithout">Nuits notées dont la journée d'habitudes de la veille ne la présente pas.</param>
/// <param name="AverageWith">Score moyen sur 100 (une décimale) ; null si <see cref="Status"/> est « insufficient ».</param>
/// <param name="AverageWithout">Score moyen sur 100 (une décimale) ; null si <see cref="Status"/> est « insufficient ».</param>
/// <param name="Difference">AverageWith − AverageWithout (une décimale) ; null si <see cref="Status"/> est « insufficient ».</param>
/// <param name="Status">Voir <see cref="HabitLinkStatus"/>.</param>
public sealed record HabitLinkDto(
    string Key,
    string Threshold,
    int NightsWith,
    int NightsWithout,
    decimal? AverageWith,
    decimal? AverageWithout,
    decimal? Difference,
    string Status);

/// <param name="Start">Première nuit de la fenêtre (date du réveil, incluse).</param>
/// <param name="End">Dernière nuit de la fenêtre : aujourd'hui (page Habitudes) ou fin de la plage (rapport).</param>
/// <param name="WindowDays">Nombre de nuits de la fenêtre.</param>
/// <param name="PairedNights">Nuits notées qui ont une journée d'habitudes la veille.</param>
/// <param name="MinimumNightsPerSide">Nuits exigées avec ET sans l'habitude pour comparer.</param>
/// <param name="SimilarThreshold">Écart (points sur 100) sous lequel la différence n'est pas jugée nette.</param>
/// <param name="Habits">Habitudes comparables d'abord (écart le plus grand en premier), puis les autres.</param>
public sealed record HabitLinksDto(
    DateOnly Start,
    DateOnly End,
    int WindowDays,
    int PairedNights,
    int MinimumNightsPerSide,
    decimal SimilarThreshold,
    IReadOnlyList<HabitLinkDto> Habits)
{
    /// <summary>Au moins une habitude a assez de nuits des deux côtés.</summary>
    public bool HasComparisons => Habits.Any(h => h.Status != HabitLinkStatus.Insufficient);
}

/// <param name="Text">Formulation en une à trois phrases, dans la langue de l'interface.</param>
/// <param name="Source">« ai » (fournisseur configuré), « demo » (texte de démonstration) ou « fallback » (texte sans IA).</param>
public sealed record HabitLinksNarrativeDto(string Text, string Source)
{
    public const string Ai = "ai";
    public const string Demo = "demo";
    public const string Fallback = "fallback";
}
