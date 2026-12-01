using System.Data;
using Microsoft.EntityFrameworkCore;
using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Common;
using sleeptracker.Enums;
namespace sleeptracker.Services;

public sealed partial class AdminArticleService
{
    private Task<bool> HasActiveRoleAsync(string userId, string[] roles, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Id == userId && u.Status == AccountStatus.Active &&
            db.UserRoles.Any(ur => ur.UserId == userId && db.Roles.Any(r => r.Id == ur.RoleId && roles.Contains(r.Name!))), ct);

    public async Task<IReadOnlyList<AdminArticleDto>> GetMineAsync(string userId, CancellationToken ct = default)
    {
        if (!await HasActiveRoleAsync(userId, ["Redacteur"], ct)) return [];
        return await db.Articles.AsNoTracking().Where(a => a.AuthorUserId == userId && a.RequiresReview)
            .OrderBy(a => a.Title).ThenBy(a => a.Id).Select(Projection).ToListAsync(ct);
    }

    public async Task<AdminArticleDto?> GetOwnAsync(string userId, int id, CancellationToken ct = default)
    {
        if (!await HasActiveRoleAsync(userId, ["Redacteur"], ct)) return null;
        return await db.Articles.AsNoTracking().Where(a => a.Id == id && a.AuthorUserId == userId && a.RequiresReview)
            .Select(Projection).SingleOrDefaultAsync(ct);
    }

    public async Task<SaveResult<ArticleSaveStatus>> SaveWriterAsync(string userId, SaveArticleCommand command, CancellationToken ct = default) =>
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await HasActiveRoleAsync(userId, ["Redacteur"], ct)) return new SaveResult<ArticleSaveStatus>(ArticleSaveStatus.Forbidden, []);
            // L'auteur et l'état sont relus sous transaction ; aucun champ du formulaire ne les fixe.
            var result = await SaveCoreAsync(userId, command, true, ct);
            if (result.Status == ArticleSaveStatus.Saved) await transaction.CommitAsync(ct);
            return result;
        });

    public async Task<ArticleSaveStatus> SubmitAsync(string userId, int id, CancellationToken ct = default) =>
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await HasActiveRoleAsync(userId, ["Redacteur"], ct)) return ArticleSaveStatus.Forbidden;
            // Chaque soumission reçoit sa version ; un ancien formulaire ne peut pas approuver un contenu corrigé.
            var token = Guid.NewGuid().ToString("N");
            var count = await db.Articles.Where(a => a.Id == id && a.AuthorUserId == userId && a.RequiresReview &&
                (a.Status == ArticleStatus.Draft || a.Status == ArticleStatus.Rejected))
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.SubmissionToken, token).SetProperty(a => a.Status, ArticleStatus.Submitted)
                    .SetProperty(a => a.RejectionReason, (string?)null).SetProperty(a => a.PublishedAt, (DateTime?)null), ct);
            if (count == 1)
            {
                AuditTrail.Add(db, userId, AuditAction.SubmitArticle, AuditCategory.Article, new { ArticleId = id }, time.GetUtcNow().UtcDateTime);
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
            return count == 1 ? ArticleSaveStatus.Saved : ArticleSaveStatus.Conflict;
        });

    public async Task<SaveResult<ArticleSaveStatus>> ReviewAsync(string reviewerId, int id, bool accepted, string? reason, string? submissionToken, CancellationToken ct = default) =>
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await HasActiveRoleAsync(reviewerId, ["SuperAdmin", "AdminArticle"], ct)) return new SaveResult<ArticleSaveStatus>(ArticleSaveStatus.Forbidden, []);
            if(string.IsNullOrEmpty(submissionToken)) return new SaveResult<ArticleSaveStatus>(ArticleSaveStatus.Conflict, []);
            reason = reason?.Trim();
            if (!accepted && (string.IsNullOrWhiteSpace(reason) || reason.Length > 2000))
                return new SaveResult<ArticleSaveStatus>(ArticleSaveStatus.InvalidInput,
                    [new("Reason", "invalid", "Give a rejection reason of 1 to 2000 characters.")]);
            var now = time.GetUtcNow().UtcDateTime;
            var count = await db.Articles.Where(a => a.Id == id && a.RequiresReview && a.AuthorUserId != reviewerId && a.Status == ArticleStatus.Submitted && a.SubmissionToken == submissionToken)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, accepted ? ArticleStatus.Published : ArticleStatus.Rejected)
                    .SetProperty(a => a.PublishedAt, accepted ? now : (DateTime?)null)
                    .SetProperty(a => a.RejectionReason, accepted ? null : reason), ct);
            if (count == 1)
            {
                AuditTrail.Add(db, reviewerId, accepted ? AuditAction.PublishArticle : AuditAction.RejectArticle,
                    AuditCategory.Article, new { ArticleId = id }, now);
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
            return new SaveResult<ArticleSaveStatus>(count == 1 ? ArticleSaveStatus.Saved : ArticleSaveStatus.Conflict, []);
        });
}
