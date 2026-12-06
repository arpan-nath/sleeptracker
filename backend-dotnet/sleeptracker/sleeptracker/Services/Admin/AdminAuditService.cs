using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Services;

public sealed class AdminAuditService(ApplicationDbContext db) : IAdminAuditService
{
    private const int PageSize = 20;

    internal static Task<List<string>> RolesAsync(ApplicationDbContext db, string userId, CancellationToken ct) =>
        (from ur in db.UserRoles.AsNoTracking()
         join role in db.Roles.AsNoTracking() on ur.RoleId equals role.Id
         where ur.UserId == userId
         select role.Name!).ToListAsync(ct);

    internal static IQueryable<AuditLog> ScopedQuery(ApplicationDbContext db, bool canViewAll)
    {
        var query = db.AuditLogs.AsNoTracking();
        return canViewAll ? query : query.Where(a => a.Category == AuditCategory.UserManagement);
    }

    internal static IQueryable<AdminAuditEntryDto> Project(IQueryable<AuditLog> query) =>
        query.Select(a => new AdminAuditEntryDto(
            a.Id,
            a.CreatedAt,
            a.Action,
            a.Category,
            a.PerformedByUserId,
            a.PerformedByUser != null ? (a.PerformedByUser.Email ?? a.PerformedByUser.UserName) : null,
            a.AffectedUserId,
            a.AffectedUser != null ? (a.AffectedUser.Email ?? a.AffectedUser.UserName) : null,
            a.Details,
            a.IpAddress));

    public async Task<AdminAuditPageDto> SearchAsync(string actorId, AdminAuditQuery query, CancellationToken ct = default)
    {
        var actorRoles = await RolesAsync(db, actorId, ct);
        var search = (query.Search ?? "").Trim();
        if (search.Length > 256) search = search[..256];

        if (!AdminAuditAccess.CanViewUserAudit(actorRoles))
            return new([], false, query.Category, query.Action, search, 1, 1, 0);

        var canViewAll = AdminAuditAccess.CanViewAllCategories(actorRoles);
        var q = ScopedQuery(db, canViewAll);

        var importance = string.IsNullOrWhiteSpace(query.Importance) ? null : query.Importance.Trim();
        if (importance is not null)
        {
            // Même classement que les pastilles ; filtrage SQL avant le total et la pagination.
            var actions = Enum.GetValues<AuditAction>().Where(action => AdminAuditFormatter.Importance(action) == importance).ToArray();
            q = q.Where(a => actions.Contains(a.Action));
        }
        if (query.From is { } from) q = q.Where(a => a.CreatedAt >= from.ToDateTime(TimeOnly.MinValue));
        if (query.To is { } to && to < DateOnly.MaxValue)
        {
            var after = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
            q = q.Where(a => a.CreatedAt < after);
        }
        if (query.Category.HasValue)
            q = q.Where(a => a.Category == query.Category.Value);
        if (query.Action.HasValue)
            q = q.Where(a => a.Action == query.Action.Value);
        if (search.Length > 0)
        {
            var normalized = search.ToUpperInvariant();
            q = q.Where(a =>
                (a.PerformedByUser != null && a.PerformedByUser.NormalizedEmail != null && a.PerformedByUser.NormalizedEmail.Contains(normalized))
                || (a.AffectedUser != null && a.AffectedUser.NormalizedEmail != null && a.AffectedUser.NormalizedEmail.Contains(normalized)));
        }

        var roleFilter = string.IsNullOrWhiteSpace(query.RoleFilter) ? null : query.RoleFilter.Trim();
        if (roleFilter is not null)
        {
            var members = from ur in db.UserRoles
                          join role in db.Roles on ur.RoleId equals role.Id
                          where role.Name == roleFilter
                          select ur.UserId;
            q = q.Where(a => members.Contains(a.PerformedByUserId!) || members.Contains(a.AffectedUserId!));
        }

        var total = await q.CountAsync(ct);
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);

        var entries = await Project(
                q.OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
                    .Skip((page - 1) * PageSize)
                    .Take(PageSize))
            .ToListAsync(ct);

        return new(entries, canViewAll, canViewAll ? query.Category : null, query.Action, search, page, pageCount, total, query.From, query.To, roleFilter, importance);
    }

    public async Task<IReadOnlyList<AdminAuditEntryDto>> GetRecentAsync(string actorId, int take = 8, CancellationToken ct = default)
    {
        var actorRoles = await RolesAsync(db, actorId, ct);
        if (!AdminAuditAccess.CanViewUserAudit(actorRoles)) return [];
        var canViewAll = AdminAuditAccess.CanViewAllCategories(actorRoles);
        var limit = Math.Clamp(take, 1, 50);
        return await Project(
                ScopedQuery(db, canViewAll)
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
                    .Take(limit))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AdminAuditEntryDto>> GetForUserAsync(string actorId, string targetUserId, int take = 10, CancellationToken ct = default)
    {
        var actorRoles = await RolesAsync(db, actorId, ct);
        if (!AdminAuditAccess.CanViewUserAudit(actorRoles)) return [];
        var canViewAll = AdminAuditAccess.CanViewAllCategories(actorRoles);
        var limit = Math.Clamp(take, 1, 50);
        return await Project(
                ScopedQuery(db, canViewAll)
                    .Where(a => a.PerformedByUserId == targetUserId || a.AffectedUserId == targetUserId)
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
                    .Take(limit))
            .ToListAsync(ct);
    }
}
