namespace sleeptracker.Services;

public sealed class ReferralWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<ReferralWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5), time);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ReferralService>().AwardDueAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Les récompenses de parrainage seront revérifiées au prochain passage.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
