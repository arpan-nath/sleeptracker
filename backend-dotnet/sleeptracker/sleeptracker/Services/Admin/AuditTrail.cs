using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Services;

/// <summary>Ajoute une trace à la sauvegarde métier courante, sans contenu personnel ni secret.</summary>
public static class AuditTrail
{
    public static async Task SaveCreationAsync(ApplicationDbContext db, string? actorId, AuditAction action,
        AuditCategory category, Func<object> details, CancellationToken ct, DateTime? at = null)
    {
        // La première sauvegarde attribue l'identifiant. La trace et la création sont validées ensemble.
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            await db.SaveChangesAsync(ct);
            Add(db, actorId, action, category, details(), at);
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public static void Add(ApplicationDbContext db, string? actorId, AuditAction action, AuditCategory category,
        object? details = null, DateTime? at = null, string? affectedUserId = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            PerformedByUserId = actorId, AffectedUserId = affectedUserId, Action = action, Category = category,
            Details = details is null ? null : JsonSerializer.Serialize(details),
            CreatedAt = at ?? DateTime.UtcNow
        });
    }
}
