// Tâches en arrière-plan : une tâche mise en file s'exécute sans bloquer l'appelant, dans sa propre portée DI ;
// une tâche en erreur est journalisée avec son identifiant et n'empêche pas les suivantes.
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using sleeptracker.Services.Background;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Background;

public sealed class QueuedTaskWorkerTests : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private sealed class ScopedMarker;

    private readonly BackgroundTaskQueue _queue = new();
    private readonly ListLogger<QueuedTaskWorker> _logger = new();
    private readonly ServiceProvider _services;
    private readonly QueuedTaskWorker _worker;

    public QueuedTaskWorkerTests()
    {
        _services = new ServiceCollection().AddScoped<ScopedMarker>().BuildServiceProvider();
        _worker = new QueuedTaskWorker(_queue, _services.GetRequiredService<IServiceScopeFactory>(), _logger);
    }

    public Task InitializeAsync() => _worker.StartAsync(CancellationToken.None);

    public async Task DisposeAsync()
    {
        await _worker.StopAsync(CancellationToken.None);
        _worker.Dispose();
        await _services.DisposeAsync();
    }

    [Fact]
    public async Task Tache_en_file_s_execute_sans_bloquer_l_appelant()
    {
        var release = new TaskCompletionSource();
        var done = new TaskCompletionSource();

        var enqueue = _queue.EnqueueAsync("lente", async (_, ct) =>
        {
            await release.Task.WaitAsync(ct);
            done.SetResult();
        });

        // EnqueueAsync rend la main alors que la tâche attend encore
        Assert.True(enqueue.IsCompletedSuccessfully);
        Assert.False(done.Task.IsCompleted);

        release.SetResult();
        await done.Task.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Chaque_tache_a_sa_propre_portee_DI()
    {
        var markers = new List<ScopedMarker>();
        var done = new TaskCompletionSource();

        for (var i = 0; i < 2; i++)
        {
            var last = i == 1;
            await _queue.EnqueueAsync("portee", (services, _) =>
            {
                // Même instance dans une tâche, instance différente d'une tâche à l'autre
                Assert.Same(services.GetRequiredService<ScopedMarker>(), services.GetRequiredService<ScopedMarker>());
                markers.Add(services.GetRequiredService<ScopedMarker>());
                if (last) done.SetResult();
                return Task.CompletedTask;
            });
        }

        await done.Task.WaitAsync(Timeout);
        Assert.Equal(2, markers.Count);
        Assert.NotSame(markers[0], markers[1]);
    }

    [Fact]
    public async Task Tache_en_erreur_est_journalisee_et_n_arrete_pas_le_service()
    {
        var next = new TaskCompletionSource();

        var failingId = await _queue.EnqueueAsync("en-erreur", (_, _) => throw new InvalidOperationException("boum"));
        await _queue.EnqueueAsync("suivante", (_, _) =>
        {
            next.SetResult();
            return Task.CompletedTask;
        });

        await next.Task.WaitAsync(Timeout);
        var error = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains("en-erreur", error.Message);
        Assert.Contains(failingId.ToString(), error.Message);
        Assert.IsType<InvalidOperationException>(error.Exception);
        Assert.NotNull(_worker.ExecuteTask);
        Assert.False(_worker.ExecuteTask!.IsCompleted);
    }

    [Fact]
    public async Task Tache_reussie_est_journalisee_avec_son_identifiant()
    {
        var done = new TaskCompletionSource();
        var id = await _queue.EnqueueAsync("rapide", (_, _) =>
        {
            done.SetResult();
            return Task.CompletedTask;
        });

        await done.Task.WaitAsync(Timeout);
        // Le journal suit la fin du délégué : on attend qu'il soit écrit
        var deadline = DateTime.UtcNow + Timeout;
        while (!_logger.Entries.Any(e => e.Message.Contains(id.ToString())) && DateTime.UtcNow < deadline)
            await Task.Delay(10);

        var entry = Assert.Single(_logger.Entries, e => e.Message.Contains(id.ToString()));
        Assert.Equal(LogLevel.Information, entry.Level);
    }

    [Fact]
    public async Task Nom_vide_est_refuse()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _queue.EnqueueAsync(" ", (_, _) => Task.CompletedTask).AsTask());
    }
}
