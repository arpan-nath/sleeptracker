using sleeptracker.Data;
using sleeptracker.DTOs.Admin;

namespace sleeptracker.Services.Admin.Ai;

// Contrat sortant fermé : aucun identifiant, courriel, titre d'article ou contenu libre.
public sealed record AdminSummaryInput(DateOnly From, DateOnly To, DateOnly PreviousFrom, DateOnly PreviousTo,
    IReadOnlyList<AdminMetricComparison> Metrics);
public sealed record AdminSummaryResult(AdminSummaryInput Data, string Summary, DateTime GeneratedAt);
public interface IAdminSummaryWriter
{
    Task<string> WriteAsync(AdminSummaryInput input, CancellationToken ct);
}

public sealed class AdminSummaryService(AdminStatisticsService statistics, ApplicationDbContext db,
    IAdminSummaryWriter writer, TimeProvider time)
{
    public async Task<AdminSummaryResult> GenerateAsync(string actorId, DateOnly from, DateOnly to,
        StatisticsPeriod period, CancellationToken ct = default)
    {
        var result = await statistics.GetAsync(actorId, from, to, period, ct);
        if (result.Access is not { HasPeriodStatistics: true }) throw new UnauthorizedAccessException();
        if (result.Comparison is not { } comparison)
            throw new ArgumentException("Comparison unavailable.");
        var input = new AdminSummaryInput(result.From, result.To, comparison.PreviousFrom, comparison.PreviousTo, comparison.Metrics);
        var summary = await writer.WriteAsync(input, ct);
        // Un retrait de rôle ou une suspension pendant l'appel long ne doit pas exposer l'ancien périmètre.
        var currentAccess = await AdminStatisticsAccess.ForAsync(db, actorId, ct);
        if (currentAccess != result.Access) throw new UnauthorizedAccessException();
        return new(input, summary, time.GetUtcNow().UtcDateTime);
    }
}
