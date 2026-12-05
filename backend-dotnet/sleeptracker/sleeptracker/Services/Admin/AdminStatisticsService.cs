using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;

namespace sleeptracker.Services;

public sealed class AdminStatisticsService(ApplicationDbContext db, TimeProvider time)
{
    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
    private static DateOnly DefaultStart(DateOnly end) => DateOnly.FromDayNumber(Math.Max(0, end.DayNumber - 29));

    public (string Field, string Message)? ValidateSelection(DateOnly? from, DateOnly? to, StatisticsPeriod period)
    {
        var today = Today;
        var end = to ?? today;
        return ValidateSelection(from ?? DefaultStart(end), end, period, today);
    }

    private static (string Field, string Message)? ValidateSelection(DateOnly start, DateOnly end, StatisticsPeriod period, DateOnly today)
    {
        if (!Enum.IsDefined(period)) return ("period", "Choose a valid grouping.");
        if (end < start) return ("to", "The end date must be on or after the start date.");
        if (end > today) return ("to", "The end date cannot be in the future.");
        var days = end.DayNumber - start.DayNumber + 1;
        if (period == StatisticsPeriod.Day && days > 367)
            return ("to", "With daily grouping, choose a range of 367 days or less.");
        if (days > 3661) return ("to", "Choose a date range of 3,661 days or less.");
        return null;
    }

    public async Task<AdminStatisticsDto> GetAsync(string actorId, DateOnly? from, DateOnly? to, StatisticsPeriod period, CancellationToken ct)
        => await GetCoreAsync(from, to, period, await AdminStatisticsAccess.ForAsync(db, actorId, ct), ct);

    internal Task<AdminStatisticsDto> GetAsync(DateOnly? from, DateOnly? to, StatisticsPeriod period, CancellationToken ct)
        => GetCoreAsync(from, to, period, AdminStatisticsAccess.All, ct);

    private async Task<AdminStatisticsDto> GetCoreAsync(DateOnly? from, DateOnly? to, StatisticsPeriod period, AdminStatisticsAccess access, CancellationToken ct)
    {
        var today = Today;
        var end = to ?? today;
        var start = from ?? DefaultStart(end);
        if (ValidateSelection(start, end, period, today) is { } error)
            throw new ArgumentException(error.Message, error.Field);
        var first = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var after = end.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var registrations = await db.Users.AsNoTracking().Where(u => access.Accounts && u.CreatedAt >= first && u.CreatedAt < after)
            .GroupBy(u => u.CreatedAt.Date).Select(g => new { Date = g.Key, Count = g.LongCount() }).ToListAsync(ct);
        var reports = await db.Reports.AsNoTracking().Where(r => access.Reports && r.PdfPath != null && r.CreatedAt >= first && r.CreatedAt < after)
            .GroupBy(r => r.CreatedAt.Date).Select(g => new { Date = g.Key, Count = g.LongCount() }).ToListAsync(ct);
        var credits = await db.CreditTransactions.AsNoTracking().Where(t => access.Credits && t.Type == CreditTransactionType.Purchase && t.CreatedAt >= first && t.CreatedAt < after)
            .GroupBy(t => t.CreatedAt.Date).Select(g => new { Date = g.Key, Count = g.Sum(t => (long)t.Amount) }).ToListAsync(ct);
        var activity = await db.AccountActivityDays.AsNoTracking().Where(a => access.Accounts && a.Date >= start && a.Date <= end)
            .Select(a => new { a.Date, a.UserId }).ToListAsync(ct);
        var visits = await db.ArticleVisitDays.AsNoTracking().Where(a => access.Articles && a.Date >= start && a.Date <= end).ToListAsync(ct);
        var articleTotals = visits.GroupBy(v => v.ArticleId).Select(g => new { Id = g.Key, Views = g.Sum(v => v.Views) })
            .OrderByDescending(v => v.Views).ThenBy(v => v.Id).Take(10).ToList();
        var ids = articleTotals.Select(a => a.Id).ToArray();
        var titles = await db.Articles.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Title, ct);
        var started = await db.SiteActivityCollections.AsNoTracking().MinAsync(c => (DateTime?)c.StartedAt, ct);
        var dates = Enumerable.Range(0, end.DayNumber - start.DayNumber + 1).Select(start.AddDays)
            .Select(d => Bucket(d, period)).Distinct().ToList();
        var points = dates.Select(d => new AdminStatisticsPoint(d,
            access.Accounts ? registrations.Where(v => Bucket(DateOnly.FromDateTime(v.Date), period) == d).Sum(v => v.Count) : null,
            access.Reports ? reports.Where(v => Bucket(DateOnly.FromDateTime(v.Date), period) == d).Sum(v => v.Count) : null,
            access.Credits ? credits.Where(v => Bucket(DateOnly.FromDateTime(v.Date), period) == d).Sum(v => v.Count) : null,
            access.Accounts ? activity.Where(v => Bucket(v.Date, period) == d).Select(v => v.UserId).Distinct().LongCount() : null,
            access.Articles ? visits.Where(v => Bucket(v.Date, period) == d).Sum(v => v.Views) : null,
            started.HasValue && end >= DateOnly.FromDateTime(started.Value) && Bucket(DateOnly.FromDateTime(started.Value), period) <= d)).ToList();
        return new(start, end, period, started, points, access.Accounts ? activity.Select(a => a.UserId).Distinct().LongCount() : null,
            articleTotals.Select(a => new AdminArticleViews(a.Id, titles.GetValueOrDefault(a.Id), a.Views)).ToList(), access);
    }

    public static DateOnly Bucket(DateOnly date, StatisticsPeriod period) => period switch
    {
        StatisticsPeriod.Week => date.AddDays(-((int)date.DayOfWeek + 6) % 7),
        StatisticsPeriod.Month => new(date.Year, date.Month, 1),
        StatisticsPeriod.Year => new(date.Year, 1, 1),
        _ => date
    };
}
