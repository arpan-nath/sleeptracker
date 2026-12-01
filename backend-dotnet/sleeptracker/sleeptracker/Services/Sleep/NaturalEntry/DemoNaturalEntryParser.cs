// Services/Sleep/NaturalEntry/DemoNaturalEntryParser.cs — lecture de démonstration, sans IA, en développement et dans
// les tests seulement (fournisseur d'IA à décider, #51). Déterministe : quelques expressions simples en français,
// anglais et espagnol (« 23 h 30 », « 11:30 pm », « 20 min », « 2 réveils », « qualité 7 », « reposé 6 »).
// La page l'indique (« proposition de démonstration »). Le résultat passe par la même validation que l'IA.
using System.Globalization;
using System.Text.RegularExpressions;

namespace sleeptracker.Services.Sleep.NaturalEntry;

public sealed partial class DemoNaturalEntryParser : INaturalEntryParser
{
    public bool IsAvailable => true;
    public bool IsDemo => true;

    public Task<NaturalEntryCandidate> ParseAsync(string sentence, DateOnly today, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var times = Times(sentence);
        return Task.FromResult(new NaturalEntryCandidate(
            Date: today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Bedtime: times.ElementAtOrDefault(0),
            WakeTime: times.ElementAtOrDefault(1),
            SleepOnsetMinutes: HalfHour().IsMatch(sentence) ? 30 : Number(Onset(), sentence),
            Awakenings: Awakenings(sentence),
            QualityRating: Number(Quality(), sentence),
            RefreshmentRating: Number(Refreshment(), sentence)));
    }

    /// <summary>Heures dans l'ordre de la phrase (« HH:mm ») : la première est le coucher, la deuxième le lever.</summary>
    private static List<string> Times(string sentence)
    {
        var found = new List<(int Index, string Value)>();
        foreach (Match match in Clock().Matches(sentence))
        {
            var hour = int.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture);
            var minute = match.Groups["m"].Success ? int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture) : 0;
            var meridiem = match.Groups["ampm"].Value.Replace(".", "").ToLowerInvariant();
            if (meridiem.Length > 0)
            {
                if (hour is < 1 or > 12) continue;
                hour = hour % 12 + (meridiem == "pm" ? 12 : 0);
            }
            else if (!match.Groups["sep"].Success || hour > 23) continue; // « 20 min », « 30 » : pas une heure
            found.Add((match.Index, $"{hour:00}:{minute:00}"));
        }
        foreach (Match match in Midnight().Matches(sentence))
            found.Add((match.Index, "00:00"));
        return found.OrderBy(t => t.Index).Select(t => t.Value).ToList();
    }

    private static int? Awakenings(string sentence)
    {
        if (NoAwakening().IsMatch(sentence)) return 0;
        if (Twice().IsMatch(sentence)) return 2;
        if (Once().IsMatch(sentence)) return 1;
        return Number(AwakeningCount(), sentence);
    }

    private static int? Number(Regex regex, string sentence) =>
        regex.Match(sentence) is { Success: true } match
        && int.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n
            : null;

    [GeneratedRegex(@"(?<![\d:.,])(?<h>\d{1,2})(?:\s*(?<sep>h|:)\s*(?<m>[0-5]\d)?)?\s*(?<ampm>a\.?m\.?|p\.?m\.?)?(?![\d])",
        RegexOptions.IgnoreCase)]
    private static partial Regex Clock();

    [GeneratedRegex(@"\b(?:minuit|midnight|medianoche)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Midnight();

    [GeneratedRegex(@"(?<![\d.,-])(?<n>\d+)\s*(?:min|minutes?|minutos?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Onset();

    [GeneratedRegex(@"demi-heure|half an hour|media hora", RegexOptions.IgnoreCase)]
    private static partial Regex HalfHour();

    [GeneratedRegex(@"(?<![\d.,-])(?<n>\d+)\s*(?:réveils?|fois|awakenings?|times|despertares|veces)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AwakeningCount();

    [GeneratedRegex(@"aucun réveil|sans (?:me )?réveiller|pas réveillé|no awakenings?|without waking|didn't wake|sin despertar|ningún despertar",
        RegexOptions.IgnoreCase)]
    private static partial Regex NoAwakening();

    [GeneratedRegex(@"\b(?:une fois|once|una vez)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Once();

    [GeneratedRegex(@"\b(?:deux fois|twice|dos veces)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Twice();

    [GeneratedRegex(@"(?:qualit[ée]|quality|calidad)\D{0,15}?(?<n>\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Quality();

    [GeneratedRegex(@"(?:repos\w*|rested|refreshed|descans\w*)\D{0,15}?(?<n>\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Refreshment();
}
