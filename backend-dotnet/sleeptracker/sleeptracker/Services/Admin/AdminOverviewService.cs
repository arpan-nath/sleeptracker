using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Services.Writers;

namespace sleeptracker.Services;

public sealed class AdminOverviewService(ApplicationDbContext db, TimeProvider time) : IAdminOverviewService
{
    private const int RecentAuditLimit = 8;

    public async Task<AdminOverviewDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var registrations = await db.Users.AsNoTracking().LongCountAsync(cancellationToken);
        var reports = await db.Reports.AsNoTracking().LongCountAsync(r => r.PdfPath != null, cancellationToken);
        // Le webhook confirmé écrit Purchase. Les commandes en attente et annulées ne comptent pas.
        // Les achats anonymisés après suppression du compte restent des ventes.
        var credits = await db.CreditTransactions.AsNoTracking()
            .Where(t => t.Type == CreditTransactionType.Purchase)
            .SumAsync(t => (long?)t.Amount, cancellationToken) ?? 0;
        var demo = await db.Users.AnyAsync(u => u.Id.StartsWith("manual78-"), cancellationToken);
        return new(registrations, reports, credits, HasManualTestData: demo);
    }

    public async Task<AdminOverviewDto> GetAsync(string actorId, CancellationToken cancellationToken = default)
    {
        var core = await GetAsync(cancellationToken);
        var roles = await AdminAuditService.RolesAsync(db, actorId, cancellationToken);

        long? suspendedAccounts = AdminUserAccess.Roles.Any(roles.Contains)
            ? await db.Users.AsNoTracking().LongCountAsync(u => u.Status == AccountStatus.Suspended, cancellationToken)
            : null;

        long? pendingArticles = null;
        long? publishedArticles = null;
        if (AdminArticleAccess.Roles.Any(roles.Contains))
        {
            var now = time.GetUtcNow().UtcDateTime;
            pendingArticles = await db.Articles.AsNoTracking()
                .LongCountAsync(a => a.Status == ArticleStatus.Submitted, cancellationToken);
            publishedArticles = await db.Articles.AsNoTracking()
                .LongCountAsync(a => a.Status == ArticleStatus.Published && a.PublishedAt != null && a.PublishedAt <= now, cancellationToken);
        }

        long? pendingWriterApplications = WriterReviewAccess.Roles.Any(roles.Contains)
            ? await db.WriterApplications.AsNoTracking()
                .LongCountAsync(w => w.Status == WriterApplicationStatus.Pending, cancellationToken)
            : null;

        long? equipmentCount = AdminEquipmentAccess.Roles.Any(roles.Contains)
            ? await db.Equipment.AsNoTracking().LongCountAsync(cancellationToken)
            : null;

        var canViewAudit = AdminAuditAccess.CanViewUserAudit(roles);
        IReadOnlyList<AdminAuditEntryDto> recentAudit = [];
        if (canViewAudit)
        {
            var canViewAll = AdminAuditAccess.CanViewAllCategories(roles);
            recentAudit = await AdminAuditService.Project(
                    AdminAuditService.ScopedQuery(db, canViewAll)
                        .OrderByDescending(a => a.CreatedAt)
                        .ThenByDescending(a => a.Id)
                        .Take(RecentAuditLimit))
                .ToListAsync(cancellationToken);
        }

        var queues = new AdminOverviewQueuesDto(
            suspendedAccounts,
            pendingArticles,
            publishedArticles,
            pendingWriterApplications,
            equipmentCount);

        return core with
        {
            Queues = queues,
            RecentAudit = recentAudit,
            CanViewAudit = canViewAudit
        };
    }
}
