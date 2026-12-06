using System.Globalization;
using sleeptracker.DTOs.Admin;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Reports.Ai;

namespace sleeptracker.Services.Admin.Ai;

public sealed partial class LocalAdminSummaryWriter(HttpClient client, IOptions<LocalAiOptions> options) : IAdminSummaryWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 8 };

    public Task<AdminReportNarrative> WriteAsync(AdminSummaryInput input, CancellationToken ct)
    {
        var settings = options.Value;
        if (settings.Provider != "Ollama") throw new InvalidOperationException("Rapport IA non configuré.");
        var keys = (input.Sections ?? []).Select(s => s.Key).ToArray();
        if (keys.Length == 0) throw new InvalidOperationException("Aucune section autorisée.");
        return OllamaJsonChat.RunAsync(settings.TimeoutSeconds, ct, async token =>
        {
            var schema = JsonSerializer.SerializeToElement(new {
                type="object", additionalProperties=false, required=input.Today is null ? new[] {"overview","sections","limitations"} : new[] {"overview","sections","limitations","todaySummary"},
                properties=new {
                    overview=new {type="string",minLength=1,maxLength=1000},
                    todaySummary=new {type="string",minLength=20,maxLength=1200,description="A prose paragraph describing all supplied current review items, including counts and waiting ages. Never a date."},
                    sections=new {type="array",minItems=keys.Length,maxItems=keys.Length,items=new {
                        type="object",additionalProperties=false,required=new[]{"key","assessment","attention"},
                        properties=new {key=new {type="string", @enum=keys}, assessment=new {type="string",minLength=1,maxLength=1400},attention=new {type="string",minLength=1,maxLength=800}}}},
                    limitations=new {type="string",minLength=1,maxLength=1200}
                }});
            var system = $"""
                You write a useful administrative report for SleepTrack. ALL prose MUST be in {OllamaJsonChat.Language()}.
                Return strict JSON: overview, sections (key, assessment, attention), limitations, todaySummary when todayReview is present. No HTML or Markdown.
                todaySummary: write a paragraph of sentences that summarize ONLY todayReview items, in their supplied order. These are current queues and UTC-day audit counts,
                independent from the selected historical period. The backend selected all items; never add tasks or priorities.
                Explain that pending queues CAN be reviewed and audit events CAN be checked, without deciding approval or rejection.
                Never state that an administrator already reviewed, processed, validated or completed these items.
                applications means requests by existing users for permission to write articles, not software application validation.
                An audit count is not proof of an incident, anomaly or unresolved work. No urgency or deadline is inferred.
                oldestPendingDays is the age of the oldest pending application, not every application. Article waiting age is unavailable. Application waiting age IS available when oldestPendingDays is supplied.
                The todayReview items are nonempty whenever items are supplied: describe every supplied item with its exact numeric count and oldestPendingDays when present; do not claim no items exist.
                When todayReview.items is empty, say no items were identified within these tracked queues and authorized events;
                do not claim that all administrative work is complete. No automatic action will be taken.
                Include exactly one section for EACH key provided in sections, and no other section. Keep keys unchanged.
                overview: concise overall situation. assessment: 3-5 factual sentences per section, using the available evidence.
                attention: 1-2 sentences on what the administrator could review, never an automatic decision.
                limitations: specific data limitations. Do not replace the whole report with a warning about incomplete periods.
                This is an operational review, not marketing advice. Do not praise growth, infer success, predict or invent causes.
                The input contains authoritative evidence grouped by section. Each statement specifies its time scope.
                Do not combine different statements into a trend. Current states and historical totals have NO known evolution.
                A current observed period total is NOT an increase. A comparison is permitted ONLY when an evidence statement
                explicitly includes a backend-calculated difference. Without that statement, never say increased, decreased,
                stable, growing, higher, lower, successful or improving. No cause or urgency can be inferred from a count.
                Registered accounts are stored accounts, NOT subscribers or active accounts.
                Pending writer applications are existing users requesting writer permission, NOT new registrations.
                Credits are units, NOT money or revenue. Views and clicks are NOT unique visitors, purchases or conversions.
                Describe current queues and observed activity even when comparison is unavailable.
                Do not repeat dates or years: the application displays them. Do not number paragraphs.
                The reference period may be freely selected and may overlap the analyzed period. Never assume it came before.
                Use only supplied numbers, without thousands separators. Do not compute any number yourself.
                Review pending queues when present; do not suggest accepting or rejecting specific people.
                Finish with a substantive report in {OllamaJsonChat.Language()}, including every authorized section.
                """;
            var content = await OllamaJsonChat.SendAsync(client,settings,system,
                JsonSerializer.Serialize(new { language = OllamaJsonChat.Language(), evidence = Evidence(input), todayReview = input.Today is null ? null : new { items = input.Today.Items.Select(i => new { key = i.Key, label = AdminTodayItem.LabelKey(i.Key), count = i.Count, oldestPendingDays = i.OldestPendingDays }) } },JsonOptions),schema,2400,token);
            var report = JsonSerializer.Deserialize<AdminReportNarrative>(content,JsonOptions);
            if (report is null || report.Sections is null || report.Sections.Count != keys.Length
                || !report.Sections.Select(s=>s?.Key).Order().SequenceEqual(keys.Order())
                || (input.Today is not null && (!ValidText(report.TodaySummary,1200,input) || !CoversToday(report.TodaySummary!,input.Today)))
                || !ValidText(report.Overview,1000,input) || !ValidText(report.Limitations,1200,input)
                || report.Sections.Any(s=>s is null || !ValidText(s.Assessment,1400,input) || !ValidText(s.Attention,800,input)))
                throw new InvalidOperationException("Rapport IA invalide.");
            return report;
        });
    }

    // Les périodes incomplètes ne livrent aucun ancien total : le modèle ne peut pas en déduire un écart interdit.
    internal static object Evidence(AdminSummaryInput input) => (input.Sections ?? []).Select(section => new {
        key = section.Key,
        currentState = section.CurrentState.Select(f => $"Current state / lifetime total, no evolution available: {f.Label} = {f.Value}."),
        periodFacts = input.Metrics.Where(m => SectionFor(m.Label) == section.Key).Select(m => {
            var observed = m.Current is { } current
                ? $"Observed total during the selected period: {m.Label} = {current}."
                : $"{m.Label}: selected period total unavailable.";
            if (input.ComparisonMode == StatisticsComparisonMode.None)
                return observed + " Comparison disabled by the administrator. Do not compare periods.";
            if (m.CurrentDays != m.PreviousDays)
                return observed + (m.CurrentDailyAverage is { } currentAverage && m.PreviousDailyAverage is { } referenceAverage
                    ? $" Periods have different durations. Compare ONLY daily averages: selected = {currentAverage.ToString(CultureInfo.InvariantCulture)}; reference = {referenceAverage.ToString(CultureInfo.InvariantCulture)}; backend-calculated daily average difference = {m.DailyAverageDifference!.Value.ToString(CultureInfo.InvariantCulture)}. No total comparison is permitted."
                    : " Periods have different durations. Daily comparison unavailable; distinct active accounts must not be divided by days. No claim about evolution is supported.");
            if (m.Difference is not { } difference)
                return observed + " Comparison unavailable. No claim about evolution is supported.";
            return observed + $" Both periods are complete. Reference period total = {m.Previous}; backend-calculated difference = {difference}."
                + (m.PercentChange is { } percentage ? $" Backend-calculated percentage = {percentage.ToString(CultureInfo.InvariantCulture)}%." : " Percentage unavailable.");
        })
    });

    private static string SectionFor(string label) => label switch {
        "Registered accounts" or "Active accounts" => "accounts",
        "Completed reports" => "reports", "Credits sold" => "credits", "Article views" => "articles", _ => ""
    };

    internal static bool CoversToday(string summary, AdminTodayReview today)
    {
        var figures = Number().Matches(IsoDate().Replace(summary, "")).Select(m =>
            decimal.TryParse(m.Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) ? n : -1).ToHashSet();
        return today.Items.All(item => figures.Contains(item.Count)
            && (item.OldestPendingDays is not { } days || figures.Contains(days)));
    }

    private static bool ValidText(string? text,int maximum,AdminSummaryInput input) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= maximum && !text.Contains('<') && !text.Contains('>') && KnownFigures(text,input);

    // Contrôle des chiffres seulement : la véracité sémantique du texte n'est pas garantie par ce garde-fou.
    internal static bool KnownFigures(string summary, AdminSummaryInput input)
    {
        var known = input.Metrics.SelectMany(m => m.Difference.HasValue
                ? new decimal?[] { m.Current, m.Previous, m.Difference, m.PercentChange }
                : new decimal?[] { m.Current })
            .Where(v => v.HasValue).Select(v => Math.Abs(v!.Value))
            .Concat(input.Metrics.Where(m => m.CurrentDays != m.PreviousDays && m.CurrentComplete && m.PreviousComplete).SelectMany(m => new decimal?[] { m.CurrentDailyAverage, m.PreviousDailyAverage, m.DailyAverageDifference }).Where(v => v.HasValue).Select(v => Math.Abs(v!.Value)))
            .Concat((input.Sections ?? []).SelectMany(s=>s.CurrentState).Select(m=>(decimal)m.Value))
            .Concat((input.Today?.Items ?? []).SelectMany(i => i.OldestPendingDays is { } days ? new decimal[] { i.Count, days } : new decimal[] { i.Count })).ToHashSet();
        var dates = new[] { input.From, input.To, input.PreviousFrom, input.PreviousTo }
            .Concat(input.Today is { } today ? new[] { today.Date } : [])
            .Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToHashSet();
        if (IsoDate().Matches(summary).Any(m => !dates.Contains(m.Value))) return false;
        var withoutDates = IsoDate().Replace(summary, "");
        return Number().Matches(withoutDates).All(m => decimal.TryParse(m.Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var number) && known.Contains(number));
    }
    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex IsoDate();
    [GeneratedRegex(@"\d+(?:[.,]\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex Number();
}
