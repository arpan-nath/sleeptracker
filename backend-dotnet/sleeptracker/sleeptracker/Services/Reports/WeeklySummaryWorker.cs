namespace sleeptracker.Services.Reports;

public sealed class WeeklySummaryWorker(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<WeeklySummaryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), time);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<WeeklySummaryService>().SendDueAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "La tâche de résumé hebdomadaire reprendra au prochain passage.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
