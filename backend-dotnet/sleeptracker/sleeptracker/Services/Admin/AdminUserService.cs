using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Models;
namespace sleeptracker.Services;

public sealed class AdminUserService(ApplicationDbContext db, TimeProvider time) : IAdminUserService
{
    private const int PageSize = 20;
    public async Task<AdminUserPageDto> SearchAsync(string? search, int page, CancellationToken ct = default, string? roleFilter = null, sleeptracker.Enums.AccountStatus? status = null)
    {
        search = (search ?? "").Trim();
        if (search.Length > 256) search = search[..256];
        var normalized = search.ToUpperInvariant();
        var query = db.Users.AsNoTracking().Where(u => normalized == "" || (u.NormalizedEmail != null && u.NormalizedEmail.Contains(normalized)));
        roleFilter = string.IsNullOrWhiteSpace(roleFilter) ? null : roleFilter.Trim();
        if (roleFilter is not null)
            query = query.Where(u => (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                where ur.UserId == u.Id && r.Name == roleFilter select ur.UserId).Any());
        if (status is not null) query = query.Where(u => u.Status == status);
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pages);
        var users = await query.OrderBy(u => u.NormalizedEmail).ThenBy(u => u.Id).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);
        var ids = users.Select(u => u.Id).ToArray();
        var roles = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id where ids.Contains(ur.UserId) select new { ur.UserId, role.Name }).ToListAsync(ct);
        return new(users.Select(u => new AdminUserDto(u.Id, u.Email ?? u.UserName ?? u.Id, u.Status,
            roles.Where(x => x.UserId == u.Id).Select(x => x.Name!).Order().ToList())).ToList(), search, page, pages, total, roleFilter, status);
    }
    private async Task<List<string>> RolesAsync(string id, CancellationToken ct) => await
        (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id where ur.UserId == id select role.Name!).ToListAsync(ct);
    public async Task<AdminUserDetailDto?> GetAsync(string actorId, string targetId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == targetId, ct);
        if (user is null) return null;
        var actor = await RolesAsync(actorId, ct); var target = await RolesAsync(targetId, ct);
        var active = await db.Users.AnyAsync(u => u.Id == actorId && u.Status == AccountStatus.Active, ct);
        var allowed = active && AdminUserAccess.CanManage(actor, target);
        var known = await db.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync(ct);

        var recentTransactions = await db.CreditTransactions.AsNoTracking()
            .Where(t => t.UserId == targetId)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Take(10)
            .Select(t => new AdminUserCreditTransactionDto(t.Id, t.Type, t.Amount, t.Balance, t.ReferenceId, t.CreatedAt))
            .ToListAsync(ct);
        var creditBalance = recentTransactions.FirstOrDefault()?.Balance ?? 0;

        var reportCount = await db.Reports.AsNoTracking()
            .CountAsync(r => r.UserId == targetId, ct);
        var recentReports = await db.Reports.AsNoTracking()
            .Where(r => r.UserId == targetId)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(10)
            .Select(r => new AdminUserReportDto(r.Id, r.DateRangeStart, r.DateRangeEnd, r.CreatedAt))
            .ToListAsync(ct);

        IReadOnlyList<AdminAuditEntryDto> recentAuditLogs = [];
        if (AdminAuditAccess.CanViewUserAudit(actor))
        {
            var canViewAll = AdminAuditAccess.CanViewAllCategories(actor);
            recentAuditLogs = await AdminAuditService.Project(
                    AdminAuditService.ScopedQuery(db, canViewAll)
                        .Where(a => a.PerformedByUserId == targetId || a.AffectedUserId == targetId)
                        .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                        .Take(10))
                .ToListAsync(ct);
        }

        return new(new(user.Id, user.Email ?? user.UserName ?? user.Id, user.Status, target.Order().ToList()),
            allowed && actorId != targetId && user.Status != AccountStatus.Deactivated,
            allowed ? known.Where(role => (role != "Redacteur" || target.Contains(role)) && AdminUserAccess.CanChangeRole(actor, role) && !(actorId == targetId && role == "SuperAdmin")).ToList() : [],
            user.ConcurrencyStamp ?? "",
            creditBalance,
            recentTransactions,
            reportCount,
            recentReports,
            recentAuditLogs);
    }
    public Task<AdminUserChangeStatus> ChangeStatusAsync(string actorId, string targetId, bool suspended, CancellationToken ct = default) =>
        ChangeAsync(actorId, targetId, null, suspended, null, ct);
    public Task<AdminUserChangeStatus> ChangeRoleAsync(string actorId, string targetId, string role, bool assigned, CancellationToken ct = default, string? expectedVersion = null) =>
        ChangeAsync(actorId, targetId, role, assigned, expectedVersion, ct);

    private async Task<AdminUserChangeStatus> ChangeAsync(string actorId, string targetId, string? roleName, bool value, string? expectedVersion, CancellationToken ct)
    {
        // Lecture des permissions et écriture de l'audit dans la même transaction : pas de droits issus du formulaire.
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var actorUser = await db.Users.SingleOrDefaultAsync(u => u.Id == actorId, ct);
            var targetUser = await db.Users.SingleOrDefaultAsync(u => u.Id == targetId, ct);
            if (targetUser is null) return AdminUserChangeStatus.NotFound;
            if (actorUser?.Status != AccountStatus.Active) return AdminUserChangeStatus.Forbidden;
            // Confirmation émise pour un état précis du compte : s'il a changé depuis, elle ne vaut plus (#74).
            if (expectedVersion is not null && targetUser.ConcurrencyStamp != expectedVersion) return AdminUserChangeStatus.Conflict;
            var actor = await RolesAsync(actorId, ct); var target = await RolesAsync(targetId, ct);
            if (!AdminUserAccess.CanManage(actor, target)) return AdminUserChangeStatus.Forbidden;
            object detail; AuditAction action;
            if (roleName is null)
            {
                if (actorId == targetId) return AdminUserChangeStatus.Forbidden;
                if (targetUser.Status == AccountStatus.Deactivated) return AdminUserChangeStatus.InvalidInput;
                var status = value ? AccountStatus.Suspended : AccountStatus.Active;
                if (targetUser.Status == status) return AdminUserChangeStatus.Unchanged;
                detail = new { PreviousStatus = targetUser.Status.ToString(), Status = status.ToString() };
                targetUser.Status = status; action = AuditAction.ChangeUserStatus;
            }
            else
            {
                // Rôle retrouvé par son nom normalisé, puis nom canonique pour toutes les gardes :
                // « superadmin » ne doit pas contourner les règles écrites pour « SuperAdmin » (collation insensible à la casse).
                var normalized = roleName.ToUpperInvariant();
                var role = await db.Roles.SingleOrDefaultAsync(r => r.NormalizedName == normalized, ct);
                // La base peut ignorer casse et largeur (collation) : seule une égalité exacte du nom normalisé est acceptée.
                if (role is null || !string.Equals(role.NormalizedName, normalized, StringComparison.Ordinal)) return AdminUserChangeStatus.InvalidInput;
                var canonical = role.Name!;
                if ((canonical == "Redacteur" && value) || !AdminUserAccess.CanChangeRole(actor, canonical) || (actorId == targetId && canonical == "SuperAdmin")) return AdminUserChangeStatus.Forbidden;
                var link = await db.UserRoles.SingleOrDefaultAsync(r => r.UserId == targetId && r.RoleId == role.Id, ct);
                if ((link is not null) == value) return AdminUserChangeStatus.Unchanged;
                if (value) db.UserRoles.Add(new IdentityUserRole<string> { UserId=targetId, RoleId=role.Id });
                else db.UserRoles.Remove(link!);
                detail = new { Role = canonical, Assigned = value }; action = value ? AuditAction.AssignAdminRole : AuditAction.ChangeAdminRole;
            }
            targetUser.SecurityStamp = Guid.NewGuid().ToString();
            targetUser.ConcurrencyStamp = Guid.NewGuid().ToString();
            targetUser.UpdatedAt = time.GetUtcNow().UtcDateTime;
            db.AuditLogs.Add(new AuditLog { PerformedByUserId=actorId, AffectedUserId=targetId, Action=action,
                Category=roleName is null ? AuditCategory.UserManagement : AuditCategory.AdminManagement,
                Details=JsonSerializer.Serialize(detail), CreatedAt=targetUser.UpdatedAt });
            try
            {
                await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
                return AdminUserChangeStatus.Changed;
            }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return AdminUserChangeStatus.Conflict; }
        });
    }
}
