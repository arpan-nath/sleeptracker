using System.Text.Json;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Services;

/// <summary>Ajoute une trace à la sauvegarde métier courante, sans contenu personnel ni secret.</summary>
public static class AuditTrail
{
    public static void Add(ApplicationDbContext db, string? actorId, AuditAction action, AuditCategory category,
        object? details = null, DateTime? at = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            PerformedByUserId = actorId, Action = action, Category = category,
            Details = details is null ? null : JsonSerializer.Serialize(details),
            CreatedAt = at ?? DateTime.UtcNow
        });
    }
}
