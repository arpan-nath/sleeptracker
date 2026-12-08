using sleeptracker.Data;
using sleeptracker.Enums;
using Microsoft.EntityFrameworkCore;
using sleeptracker.DTOs.Admin;

namespace sleeptracker.Services.Admin.Ai;

public sealed record AdminCurrentMetric(string Label, long Value);
public sealed record AdminSectionFacts(string Key, IReadOnlyList<AdminCurrentMetric> CurrentState);
public sealed record AdminTodayItem(string Key, long Count, int? OldestPendingDays = null)
{
    public static string LabelKey(string key) => key switch
    {
        "applications" => "Pending writer applications", "articles" => "Pending articles",
        "deletion" => "Deletions recorded today", "sensitive" => "Sensitive actions recorded today",
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };
}
public sealed record AdminTodayReview(DateOnly Date, IReadOnlyList<AdminTodayItem> Items);
// Contrat sortant fermé : aucun identifiant, courriel, titre ou contenu libre de journal.
public sealed record AdminSummaryInput(DateOnly From, DateOnly To, DateOnly PreviousFrom, DateOnly PreviousTo,
    IReadOnlyList<AdminMetricComparison> Metrics, IReadOnlyList<AdminSectionFacts>? Sections = null, AdminTodayReview? Today = null, StatisticsComparisonMode ComparisonMode = StatisticsComparisonMode.Previous);
public sealed record AdminReportSection(string Key, string Assessment, string Attention);
public sealed record AdminReportNarrative(string Overview, IReadOnlyList<AdminReportSection> Sections, string Limitations, string? TodaySummary = null);
public sealed record AdminSummaryResult(AdminSummaryInput Data, AdminReportNarrative Report, DateTime GeneratedAt, StatisticsPeriod Period = StatisticsPeriod.Day);
public interface IAdminSummaryWriter
{
    Task<AdminReportNarrative> WriteAsync(AdminSummaryInput input, CancellationToken ct);
}

public sealed class AdminSummaryService(AdminStatisticsService statistics, ApplicationDbContext db,
    IAdminSummaryWriter writer, TimeProvider time, IAdminOverviewService overview, AdminReportCache cache)
{
    public async Task<AdminSummaryResult?> LatestAsync(string actorId, DateOnly? from, DateOnly? to,
        StatisticsPeriod? period, CancellationToken ct, StatisticsComparisonMode? comparisonMode = null, DateOnly? referenceFrom = null, DateOnly? referenceTo = null)
    {
        await AdminStatisticsAccess.ForAsync(db,actorId,ct);
        var roles = await AdminAuditService.RolesAsync(db,actorId,ct);
        var culture = System.Globalization.CultureInfo.CurrentUICulture.Name;
        if (cache.Read(actorId,culture,roles,from,to,period,comparisonMode,referenceFrom,referenceTo) is { } cached) return cached;
        // Le rapport (chiffres, période, rôles) est conservé par compte : une autre langue reçoit la prose IA
        // réécrite à partir des mêmes données. Si l'IA est indisponible, l'original est rendu et la langue attend une minute.
        var source = cache.Source(actorId,roles,from,to,period,comparisonMode,referenceFrom,referenceTo);
        if (source is null || cache.RecentTranslationFailure(actorId,culture,roles,source)) return source;
        AdminReportNarrative? narrative = null;
        try { narrative = await writer.WriteAsync(source.Data,ct); }
        catch (Exception e) when (e is TimeoutException or InvalidOperationException) { }
        // Réussi ou non, l'appel peut durer : droits et rôles sont relus avant toute restitution.
        await AdminStatisticsAccess.ForAsync(db,actorId,ct);
        var currentRoles = await AdminAuditService.RolesAsync(db,actorId,ct);
        if (!roles.Order().SequenceEqual(currentRoles.Order())) return null;
        // Pas de trace d'audit : une traduction n'est pas une génération.
        if (narrative is null) cache.MarkTranslationFailed(actorId,culture,currentRoles,source);
        else if (cache.AddTranslation(actorId,culture,currentRoles,source,source with { Report = narrative }) is { } translated) return translated;
        // Repli, ou original remplacé par une nouvelle génération pendant l'appel : rendre l'entrée actuelle, sans nouvel appel IA.
        return cache.Read(actorId,culture,currentRoles,from,to,period,comparisonMode,referenceFrom,referenceTo)
            ?? cache.Source(actorId,currentRoles,from,to,period,comparisonMode,referenceFrom,referenceTo);
    }

    public async Task<AdminSummaryResult> GenerateAsync(string actorId, DateOnly from, DateOnly to,
        StatisticsPeriod period, CancellationToken ct = default, StatisticsComparisonMode comparisonMode = StatisticsComparisonMode.Previous, DateOnly? referenceFrom = null, DateOnly? referenceTo = null)
    {
        var roles = await AdminAuditService.RolesAsync(db, actorId, ct);
        var result = await statistics.GetAsync(actorId, from, to, period, ct, comparisonMode, referenceFrom, referenceTo);
        var comparison = result.Comparison;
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
        var now = time.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var items = new List<AdminTodayItem>();
        if (totals.Queues?.PendingWriterApplications is > 0)
        {
            var oldest = await db.WriterApplications.Where(w => w.Status == WriterApplicationStatus.Pending)
                .MinAsync(w => (DateTime?)w.SubmittedAt, ct);
            items.Add(new("applications", totals.Queues.PendingWriterApplications.Value,
                oldest is { } date ? Math.Max(0, today.DayNumber - DateOnly.FromDateTime(date).DayNumber) : null));
        }
        if (totals.Queues?.PendingArticles is > 0)
            items.Add(new("articles", totals.Queues.PendingArticles.Value));
        if (AdminAuditAccess.CanViewUserAudit(roles))
        {
            var start = today.ToDateTime(TimeOnly.MinValue);
            var audit = AdminAuditService.ScopedQuery(db, AdminAuditAccess.CanViewAllCategories(roles))
                .Where(a => a.CreatedAt >= start && a.CreatedAt <= now);
            foreach (var key in new[] { "deletion", "sensitive" })
            {
                var actions = Enum.GetValues<AuditAction>().Where(a => AdminAuditFormatter.Importance(a) == key).ToArray();
                var count = await audit.LongCountAsync(a => actions.Contains(a.Action), ct);
                if (count > 0) items.Add(new(key, count));
            }
        }
        // Ordre de lecture déterministe : files en attente, puis événements récents. Aucun niveau d'urgence inféré.
        var input = new AdminSummaryInput(result.From,result.To,comparison?.PreviousFrom ?? result.From,comparison?.PreviousTo ?? result.To,result.ObservedMetrics ?? [],sections,
            new(today, items),result.ComparisonMode);
        var report = await writer.WriteAsync(input,ct);
        // Une modification des rôles pendant l'appel long invalide tout le rapport, y compris le catalogue.
        var currentAccess = await AdminStatisticsAccess.ForAsync(db,actorId,ct);
        var currentRoles = await AdminAuditService.RolesAsync(db,actorId,ct);
        if (currentAccess != result.Access || !roles.Order().SequenceEqual(currentRoles.Order())) throw new UnauthorizedAccessException();
        var resultReport = new AdminSummaryResult(input,report,time.GetUtcNow().UtcDateTime,period);
        await RecordAuditAsync(actorId, resultReport, AuditAction.GenerateAdminReport, resultReport.GeneratedAt, ct);
        cache.Save(actorId,System.Globalization.CultureInfo.CurrentUICulture.Name,currentRoles,resultReport);
        return resultReport;
    }
    public async Task<bool> RecordDownloadAsync(string actorId, AdminSummaryResult report, CancellationToken ct)
    {
        if (await LatestAsync(actorId, null, null, null, ct) != report) return false;
        await RecordAuditAsync(actorId, report, AuditAction.DownloadAdminReport, time.GetUtcNow().UtcDateTime, ct);
        return true;
    }

    private async Task RecordAuditAsync(string actorId, AdminSummaryResult report, AuditAction action, DateTime at, CancellationToken ct)
    {
        // Métadonnées uniquement : aucun contenu produit par l’IA dans le journal.
        var input = report.Data;
        AuditTrail.Add(db, actorId, action, AuditCategory.Report, new
        {
            From = input.From.ToString("yyyy-MM-dd"), To = input.To.ToString("yyyy-MM-dd"),
            ComparisonMode = input.ComparisonMode.ToString(),
            ReferenceFrom = input.ComparisonMode == StatisticsComparisonMode.None ? null : input.PreviousFrom.ToString("yyyy-MM-dd"),
            ReferenceTo = input.ComparisonMode == StatisticsComparisonMode.None ? null : input.PreviousTo.ToString("yyyy-MM-dd"),
            report.GeneratedAt
        }, at);
        await db.SaveChangesAsync(ct);
    }

}
