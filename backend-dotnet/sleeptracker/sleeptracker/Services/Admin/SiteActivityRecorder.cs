using System.Data;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Services;

public sealed class SiteActivityRecorder(IServiceScopeFactory scopes, TimeProvider time, ILogger<SiteActivityRecorder> logger)
{
    public async Task RecordAsync(string? userId, string? articleSlug, CancellationToken ct)
    {
        // Contexte indépendant : ne jamais sauvegarder un état métier resté suivi par un contrôleur.
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = time.GetUtcNow().UtcDateTime;
        var date = DateOnly.FromDateTime(now);
        try
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                if (!await db.SiteActivityCollections.AnyAsync(c => c.Id == 1, ct))
                    db.SiteActivityCollections.Add(new() { Id = 1, StartedAt = now });
                if (userId is not null && await db.Users.AnyAsync(u => u.Id == userId && u.Status == AccountStatus.Active, ct)
                    && !await db.AccountActivityDays.AnyAsync(a => a.UserId == userId && a.Date == date, ct))
                    db.AccountActivityDays.Add(new() { UserId = userId, Date = date });
                if (articleSlug is not null)
                {
                    var id = await db.Articles.Where(a => a.Slug == articleSlug && a.Status == ArticleStatus.Published && a.PublishedAt <= now)
                        .Select(a => (int?)a.Id).SingleOrDefaultAsync(ct);
                    if (id.HasValue)
                    {
                        var counter = await db.ArticleVisitDays.SingleOrDefaultAsync(v => v.ArticleId == id && v.Date == date, ct);
                        if (counter is null) db.ArticleVisitDays.Add(new() { ArticleId = id.Value, Date = date, Views = 1 });
                        else counter.Views = checked(counter.Views + 1);
                    }
                }
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            });
        }
        catch (Exception ex) when (ex is DbUpdateException or System.Data.Common.DbException or OperationCanceledException)
        {
            // La mesure ne doit pas rendre une page indisponible. Un échec reste visible dans les logs techniques.
            logger.LogWarning("Collecte statistique indisponible ({Type}).", ex.GetType().Name);
        }
    }
}
