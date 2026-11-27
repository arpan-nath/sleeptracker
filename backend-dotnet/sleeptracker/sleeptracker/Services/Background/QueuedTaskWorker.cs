// Services/Background/QueuedTaskWorker.cs — exécute une à une les tâches de BackgroundTaskQueue.
// Chaque tâche a sa propre portée DI (DbContext propre). Une tâche en erreur est journalisée avec son
// identifiant et n'arrête ni le service ni l'app.
using System.Diagnostics;

namespace sleeptracker.Services.Background;

public sealed class QueuedTaskWorker(
    BackgroundTaskQueue queue,
    IServiceScopeFactory scopes,
    ILogger<QueuedTaskWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            QueuedTask task;
            try
            {
                task = await queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            await RunAsync(task, stoppingToken);
        }
    }

    private async Task RunAsync(QueuedTask task, CancellationToken stoppingToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await task.Work(scope.ServiceProvider, stoppingToken);
            logger.LogInformation("Tâche {TaskName} ({TaskId}) terminée en {ElapsedMs} ms.",
                task.Name, task.Id, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning("Tâche {TaskName} ({TaskId}) interrompue par l'arrêt de l'app.", task.Name, task.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Tâche {TaskName} ({TaskId}) en échec.", task.Name, task.Id);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (queue.Count > 0)
            logger.LogWarning("Arrêt de l'app : {Count} tâche(s) en file non exécutée(s).", queue.Count);
    }
}
