// Services/Reports/PendingReportCleanup.cs — au démarrage, retire les rapports restés « en cours » : la file de tâches
// est en mémoire, donc une génération interrompue par un arrêt de l'app ne reprendra jamais. Aucun crédit n'avait été
// débité (le débit se fait seulement quand le PDF est prêt) : la réservation est simplement libérée.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Reports;

public sealed class PendingReportCleanup(IServiceScopeFactory scopes, ILogger<PendingReportCleanup> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var removed = await db.Reports.Where(r => r.PdfPath == null).ExecuteDeleteAsync(cancellationToken);
            if (removed > 0)
                logger.LogWarning("{Count} rapport(s) interrompu(s) par un arrêt de l'app retiré(s) : aucun crédit n'avait été utilisé.", removed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Base injoignable au démarrage : l'app démarre quand même (/health le signale)
            logger.LogWarning(ex, "Rapports interrompus non vérifiés au démarrage.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
