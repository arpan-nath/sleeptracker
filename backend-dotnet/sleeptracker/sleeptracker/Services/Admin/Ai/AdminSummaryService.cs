using sleeptracker.Data;
using Microsoft.EntityFrameworkCore;
using sleeptracker.DTOs.Admin;

namespace sleeptracker.Services.Admin.Ai;

public sealed record AdminCurrentMetric(string Label, long Value);
public sealed record AdminSectionFacts(string Key, IReadOnlyList<AdminCurrentMetric> CurrentState);
// Contrat sortant fermé : aucun identifiant, courriel, titre d'article, audit ou contenu libre.
public sealed record AdminSummaryInput(DateOnly From, DateOnly To, DateOnly PreviousFrom, DateOnly PreviousTo,
    IReadOnlyList<AdminMetricComparison> Metrics, IReadOnlyList<AdminSectionFacts>? Sections = null);
public sealed record AdminReportSection(string Key, string Assessment, string Attention);
public sealed record AdminReportNarrative(string Overview, IReadOnlyList<AdminReportSection> Sections, string Limitations);
public sealed record AdminSummaryResult(AdminSummaryInput Data, AdminReportNarrative Report, DateTime GeneratedAt, StatisticsPeriod Period = StatisticsPeriod.Day);
public interface IAdminSummaryWriter
{
    Task<AdminReportNarrative> WriteAsync(AdminSummaryInput input, CancellationToken ct);
}

public sealed class AdminSummaryService(AdminStatisticsService statistics, ApplicationDbContext db,
    IAdminSummaryWriter writer, TimeProvider time, IAdminOverviewService overview, AdminReportCache cache)
{
    public async Task<AdminSummaryResult?> LatestAsync(string actorId, DateOnly? from, DateOnly? to,
        StatisticsPeriod? period, CancellationToken ct)
    {
        await AdminStatisticsAccess.ForAsync(db,actorId,ct);
        var roles = await AdminAuditService.RolesAsync(db,actorId,ct);
        return cache.Read(actorId,System.Globalization.CultureInfo.CurrentUICulture.Name,roles,from,to,period);
    }

    public async Task<AdminSummaryResult> GenerateAsync(string actorId, DateOnly from, DateOnly to,
        StatisticsPeriod period, CancellationToken ct = default)
    {
        var roles = await AdminAuditService.RolesAsync(db, actorId, ct);
        var result = await statistics.GetAsync(actorId, from, to, period, ct);
        if (result.Comparison is not { } comparison) throw new ArgumentException("Comparison unavailable.");
        var totals = await overview.GetAsync(actorId, ct);
        var sections = new List<AdminSectionFacts>();
        void Add(string key, params (string Label, long? Value)[] values)
        {
            var visible = values.Where(v => v.Value.HasValue).Select(v => new AdminCurrentMetric(v.Label,v.Value!.Value)).ToArray();
            if (visible.Length > 0) sections.Add(new(key,visible));
        }
        Add("accounts", ("All registered accounts",totals.Registrations), ("Suspended accounts",totals.Queues?.SuspendedAccounts),
            ("Pending writer applications",totals.Queues?.PendingWriterApplications));
        Add("reports", ("All completed reports",totals.GeneratedReports));
        Add("credits", ("All purchased credits",totals.SoldCredits));
        Add("articles", ("Pending articles",totals.Queues?.PendingArticles), ("Published articles",totals.Queues?.PublishedArticles));
        long? equipmentClicks = totals.Queues?.EquipmentCount is not null
            ? await db.Equipment.SumAsync(e => (long?)e.AffiliateClickCount,ct) ?? 0 : null;
        Add("equipment", ("Catalog products",totals.Queues?.EquipmentCount), ("All affiliate clicks",equipmentClicks));
        if (sections.Count == 0) throw new UnauthorizedAccessException();
        var input = new AdminSummaryInput(result.From,result.To,comparison.PreviousFrom,comparison.PreviousTo,comparison.Metrics,sections);
        var report = await writer.WriteAsync(input,ct);
        // Une modification des rôles pendant l'appel long invalide tout le rapport, y compris le catalogue.
        var currentAccess = await AdminStatisticsAccess.ForAsync(db,actorId,ct);
        var currentRoles = await AdminAuditService.RolesAsync(db,actorId,ct);
        if (currentAccess != result.Access || !roles.Order().SequenceEqual(currentRoles.Order())) throw new UnauthorizedAccessException();
        var resultReport = new AdminSummaryResult(input,report,time.GetUtcNow().UtcDateTime,period);
        cache.Save(actorId,System.Globalization.CultureInfo.CurrentUICulture.Name,currentRoles,resultReport);
        return resultReport;
    }
}
