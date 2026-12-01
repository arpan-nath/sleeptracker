using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;

namespace sleeptracker.Services;

public sealed class AdminStatisticsService(ApplicationDbContext db, TimeProvider time)
{
    public async Task<AdminStatisticsDto> GetAsync(DateOnly? from, DateOnly? to, StatisticsPeriod period, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var end = to ?? today;
        var start = from ?? end.AddDays(-29);
        if (!Enum.IsDefined(period) || end > today || end < start || end.DayNumber - start.DayNumber > 3660
            || (period == StatisticsPeriod.Day && end.DayNumber - start.DayNumber > 366))
            throw new ArgumentException("Période statistique invalide.");
        var first = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var after = end.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var registrations = await db.Users.AsNoTracking().Where(u => u.CreatedAt >= first && u.CreatedAt < after)
            .GroupBy(u => u.CreatedAt.Date).Select(g => new { Date = g.Key, Count = g.LongCount() }).ToListAsync(ct);
        var reports = await db.Reports.AsNoTracking().Where(r => r.PdfPath != null && r.CreatedAt >= first && r.CreatedAt < after)
            .GroupBy(r => r.CreatedAt.Date).Select(g => new { Date = g.Key, Count = g.LongCount() }).ToListAsync(ct);
        var credits = await db.CreditTransactions.AsNoTracking().Where(t => t.Type == CreditTransactionType.Purchase && t.CreatedAt >= first && t.CreatedAt < after)
            .GroupBy(t => t.CreatedAt.Date).Select(g => new { Date = g.Key, Count = g.Sum(t => (long)t.Amount) }).ToListAsync(ct);
        var activity = await db.AccountActivityDays.AsNoTracking().Where(a => a.Date >= start && a.Date <= end)
            .Select(a => new { a.Date, a.UserId }).ToListAsync(ct);
        var visits = await db.ArticleVisitDays.AsNoTracking().Where(a => a.Date >= start && a.Date <= end).ToListAsync(ct);
        var articleTotals = visits.GroupBy(v => v.ArticleId).Select(g => new { Id = g.Key, Views = g.Sum(v => v.Views) })
            .OrderByDescending(v => v.Views).ThenBy(v => v.Id).Take(10).ToList();
        var ids = articleTotals.Select(a => a.Id).ToArray();
        var titles = await db.Articles.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Title, ct);
        var started = await db.SiteActivityCollections.AsNoTracking().OrderBy(c => c.Id).Select(c => (DateTime?)c.StartedAt).FirstOrDefaultAsync(ct);
        var dates = Enumerable.Range(0, end.DayNumber - start.DayNumber + 1).Select(start.AddDays)
            .Select(d => Bucket(d, period)).Distinct().ToList();
        var points = dates.Select(d => new AdminStatisticsPoint(d,
            registrations.Where(v => Bucket(DateOnly.FromDateTime(v.Date), period) == d).Sum(v => v.Count),
            reports.Where(v => Bucket(DateOnly.FromDateTime(v.Date), period) == d).Sum(v => v.Count),
            credits.Where(v => Bucket(DateOnly.FromDateTime(v.Date), period) == d).Sum(v => v.Count),
            activity.Where(v => Bucket(v.Date, period) == d).Select(v => v.UserId).Distinct().LongCount(),
            visits.Where(v => Bucket(v.Date, period) == d).Sum(v => v.Views),
            started.HasValue && end >= DateOnly.FromDateTime(started.Value) && Bucket(DateOnly.FromDateTime(started.Value), period) <= d)).ToList();
        return new(start, end, period, started, points, activity.Select(a => a.UserId).Distinct().LongCount(),
            articleTotals.Select(a => new AdminArticleViews(a.Id, titles.GetValueOrDefault(a.Id), a.Views)).ToList());
    }

    public static DateOnly Bucket(DateOnly date, StatisticsPeriod period) => period switch
    {
        StatisticsPeriod.Week => date.AddDays(-((int)date.DayOfWeek + 6) % 7),
        StatisticsPeriod.Month => new(date.Year, date.Month, 1),
        StatisticsPeriod.Year => new(date.Year, 1, 1),
        _ => date
    };
}
