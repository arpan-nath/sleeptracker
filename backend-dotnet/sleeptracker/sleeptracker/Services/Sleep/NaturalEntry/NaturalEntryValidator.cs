// Services/Sleep/NaturalEntry/NaturalEntryValidator.cs — vérification stricte, côté serveur, de ce que renvoie
// l'analyseur (#58). Chaque champ est vérifié seul : une valeur absente, mal formée ou hors bornes devient null
// (champ laissé vide), jamais une valeur corrigée ou devinée. Mêmes bornes que le formulaire (EntryLimits).
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using sleeptracker.Services.Validation;

namespace sleeptracker.Services.Sleep.NaturalEntry;

public static partial class NaturalEntryValidator
{
    /// <summary>Longueur maximale de la phrase (caractères), vérifiée avant tout appel à l'IA.</summary>
    public const int MaxSentenceLength = 300;

    /// <summary>Une phrase décrit une nuit récente : une date plus ancienne est laissée vide.</summary>
    public const int MaxDaysAgo = 7;

    /// <summary>Phrase prête à analyser : retours à la ligne et caractères de contrôle remplacés par des espaces.</summary>
    public static string Normalize(string? sentence) =>
        Spaces().Replace(new string((sentence ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()), " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <summary>
    /// Lit le contenu JSON de l'analyseur. Seul un objet est accepté (sinon <see cref="JsonException"/>) ; chaque
    /// champ de type inattendu (texte au lieu d'un nombre, nombre décimal, objet…) devient null. Les propriétés
    /// inconnues sont ignorées : elles ne peuvent jamais remplir un champ.
    /// </summary>
    public static NaturalEntryCandidate FromJson(string content)
    {
        using var document = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 4 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("Objet JSON attendu.");

        string? Text(string name) =>
            root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        int? Integer(string name) =>
            root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n)
                ? n
                : null;

        return new NaturalEntryCandidate(
            Text("date"), Text("bedtime"), Text("wakeTime"),
            Integer("sleepOnsetMinutes"), Integer("awakenings"), Integer("qualityRating"), Integer("refreshmentRating"));
    }

    /// <summary>
    /// Proposition vérifiée. <paramref name="today"/> = aujourd'hui dans le fuseau de l'utilisateur ; la date doit être
    /// entre <see cref="MaxDaysAgo"/> jours avant et aujourd'hui. Les notes (1 à 10) doivent être écrites dans la phrase
    /// (chiffres ou mot) : l'IA ne doit pas déduire une note d'un adjectif.
    /// </summary>
    public static NaturalEntryDraft Validate(NaturalEntryCandidate candidate, DateOnly today, string sentence)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return new NaturalEntryDraft(
            Date(candidate.Date, today),
            Time(candidate.Bedtime),
            Time(candidate.WakeTime),
            InRange(candidate.SleepOnsetMinutes, 0, EntryLimits.MaxSleepOnsetMinutes),
            InRange(candidate.Awakenings, 0, EntryLimits.MaxAwakenings),
            Rating(candidate.QualityRating, sentence),
            Rating(candidate.RefreshmentRating, sentence));
    }

    private static DateOnly? Date(string? value, DateOnly today) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && date <= today && date >= today.AddDays(-MaxDaysAgo)
            ? date
            : null;

    // « HH:mm » sur 24 h, exactement (pas de secondes, pas de « 7 h », pas de « 7:00 PM »)
    private static TimeOnly? Time(string? value) =>
        value is { Length: 5 } && TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : null;

    private static int? InRange(int? value, int min, int max) => value is { } n && n >= min && n <= max ? n : null;

    private static int? Rating(int? value, string sentence) =>
        InRange(value, EntryLimits.MinRating, EntryLimits.MaxRating) is { } n && Mentions(sentence, n) ? n : null;

    // Chiffres ou mot du nombre, en français, anglais et espagnol (langues de l'app)
    private static readonly string[][] NumberWords =
    [
        [],
        ["un", "une", "one", "uno", "una"],
        ["deux", "two", "dos"],
        ["trois", "three", "tres"],
        ["quatre", "four", "cuatro"],
        ["cinq", "five", "cinco"],
        ["six", "seis"],
        ["sept", "seven", "siete"],
        ["huit", "eight", "ocho"],
        ["neuf", "nine", "nueve"],
        ["dix", "ten", "diez"]
    ];

    /// <summary>Vrai si <paramref name="n"/> (1 à 10) apparaît dans la phrase comme nombre entier ou comme mot.</summary>
    public static bool Mentions(string sentence, int n)
    {
        if (n < 1 || n >= NumberWords.Length) return false;
        foreach (Match match in Numbers().Matches(sentence))
            if (int.TryParse(match.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var found) && found == n)
                return true;
        foreach (Match match in Words().Matches(sentence))
            if (NumberWords[n].Contains(match.Value.ToLowerInvariant()))
                return true;
        return false;
    }

    // Nombre entier isolé : « 7 », « 7/10 », « qualité 7, » ; pas le 7 de « 7,5 » ni de « 17 »
    [GeneratedRegex(@"(?<![\d.,])\d+(?![\d]|[.,]\d)")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Words();
}
