using Microsoft.Extensions.Caching.Memory;
using sleeptracker.DTOs.Admin;

namespace sleeptracker.Services.Admin.Ai;

// Cache borné et éphémère : aucun rapport dans le navigateur ou dans la base.
public sealed class AdminReportCache(TimeProvider time) : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 200 });
    private sealed record Entry(string[] Roles, AdminSummaryResult Report, DateTime ExpiresAt);
    public void Save(string actor, string language, IEnumerable<string> roles, AdminSummaryResult report)
        => cache.Set((actor, language), new Entry(roles.Order().ToArray(), report, time.GetUtcNow().UtcDateTime.AddMinutes(30)),
            new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) });

    public AdminSummaryResult? Read(string actor, string language, IEnumerable<string> roles,
        DateOnly? from = null, DateOnly? to = null, StatisticsPeriod? period = null, StatisticsComparisonMode? comparisonMode = null, DateOnly? referenceFrom = null, DateOnly? referenceTo = null)
    {
        if (!cache.TryGetValue<Entry>((actor, language), out var entry) || entry is null) return null;
        if (entry.ExpiresAt <= time.GetUtcNow().UtcDateTime || !entry.Roles.SequenceEqual(roles.Order())
            || (entry.Report.Data.Today is { } today && today.Date != DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime)))
        { cache.Remove((actor, language)); return null; }
        var report = entry.Report;
        return (from is null || report.Data.From == from) && (to is null || report.Data.To == to)
            && (period is null || report.Period == period)
            && (comparisonMode is null || report.Data.ComparisonMode == comparisonMode)
            && (comparisonMode != StatisticsComparisonMode.Custom || (report.Data.PreviousFrom == referenceFrom && report.Data.PreviousTo == referenceTo)) ? report : null;
    }
    public void Dispose() => cache.Dispose();
}
