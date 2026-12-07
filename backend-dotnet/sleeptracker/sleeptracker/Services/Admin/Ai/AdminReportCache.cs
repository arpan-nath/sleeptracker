using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using sleeptracker.DTOs.Admin;

namespace sleeptracker.Services.Admin.Ai;

// Cache borné et éphémère : aucun rapport dans le navigateur ou dans la base.
// Une entrée par compte : le rapport d'origine et ses versions par langue partagent la même expiration.
public sealed class AdminReportCache(TimeProvider time) : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 200 });
    private sealed record Entry(string[] Roles, AdminSummaryResult Source, string Language,
        ConcurrentDictionary<string, AdminSummaryResult> Versions, DateTime ExpiresAt);
    public void Save(string actor, string language, IEnumerable<string> roles, AdminSummaryResult report)
        => cache.Set(actor, new Entry(roles.Order().ToArray(), report, language, new() { [language] = report }, time.GetUtcNow().UtcDateTime.AddMinutes(30)),
            new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) });

    public AdminSummaryResult? Read(string actor, string language, IEnumerable<string> roles,
        DateOnly? from = null, DateOnly? to = null, StatisticsPeriod? period = null, StatisticsComparisonMode? comparisonMode = null, DateOnly? referenceFrom = null, DateOnly? referenceTo = null)
        => Valid(actor, roles) is { } entry && entry.Versions.TryGetValue(language, out var report)
            ? Matches(report, from, to, period, comparisonMode, referenceFrom, referenceTo) : null;
    // Rapport d'origine, quelle que soit la langue demandée : base de toute traduction.
    public AdminSummaryResult? Source(string actor, IEnumerable<string> roles,
        DateOnly? from = null, DateOnly? to = null, StatisticsPeriod? period = null, StatisticsComparisonMode? comparisonMode = null, DateOnly? referenceFrom = null, DateOnly? referenceTo = null)
        => Valid(actor, roles) is { } entry ? Matches(entry.Source, from, to, period, comparisonMode, referenceFrom, referenceTo) : null;
    // Sans nouveau Set : l'expiration reste celle de la génération. La première version enregistrée l'emporte.
    public AdminSummaryResult? AddTranslation(string actor, string language, IEnumerable<string> roles, AdminSummaryResult source, AdminSummaryResult translated)
        => Valid(actor, roles) is { } entry && ReferenceEquals(entry.Source, source) ? entry.Versions.GetOrAdd(language, translated) : null;

    // Expirée, rôles modifiés ou revue du jour d'une autre date UTC : l'entrée est supprimée.
    private Entry? Valid(string actor, IEnumerable<string> roles)
    {
        if (!cache.TryGetValue<Entry>(actor, out var entry) || entry is null) return null;
        var now = time.GetUtcNow().UtcDateTime;
        if (entry.ExpiresAt <= now || !entry.Roles.SequenceEqual(roles.Order())
            || (entry.Source.Data.Today is { } today && today.Date != DateOnly.FromDateTime(now)))
        { cache.Remove(actor); return null; }
        return entry;
    }
    // Une sélection différente ne supprime pas l'entrée.
    private static AdminSummaryResult? Matches(AdminSummaryResult report, DateOnly? from, DateOnly? to, StatisticsPeriod? period,
        StatisticsComparisonMode? comparisonMode, DateOnly? referenceFrom, DateOnly? referenceTo)
        => (from is null || report.Data.From == from) && (to is null || report.Data.To == to)
            && (period is null || report.Period == period)
            && (comparisonMode is null || report.Data.ComparisonMode == comparisonMode)
            && (comparisonMode != StatisticsComparisonMode.Custom || (report.Data.PreviousFrom == referenceFrom && report.Data.PreviousTo == referenceTo)) ? report : null;
    public void Dispose() => cache.Dispose();
}
