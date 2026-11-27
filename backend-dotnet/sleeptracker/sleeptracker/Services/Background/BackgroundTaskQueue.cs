// Services/Background/BackgroundTaskQueue.cs — file en mémoire (Channel borné) lue par QueuedTaskWorker.
// Les tâches encore en file à l'arrêt de l'app sont perdues : une file persistante n'est utile que si l'app
// tourne sur plusieurs instances (hors périmètre de l'issue #34).
using System.Threading.Channels;

namespace sleeptracker.Services.Background;

public sealed record QueuedTask(Guid Id, string Name, BackgroundWork Work);

public sealed class BackgroundTaskQueue : IBackgroundTaskQueue
{
    public const int DefaultCapacity = 100;

    private readonly Channel<QueuedTask> _channel;

    public BackgroundTaskQueue() : this(DefaultCapacity) { }

    public BackgroundTaskQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _channel = Channel.CreateBounded<QueuedTask>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true
        });
    }

    /// <summary>Nombre de tâches en attente d'exécution.</summary>
    public int Count => _channel.Reader.Count;

    public async ValueTask<Guid> EnqueueAsync(string name, BackgroundWork work, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(work);

        var task = new QueuedTask(Guid.NewGuid(), name, work);
        await _channel.Writer.WriteAsync(task, cancellationToken);
        return task.Id;
    }

    /// <summary>Attend la prochaine tâche. Réservé à QueuedTaskWorker (un seul lecteur).</summary>
    public ValueTask<QueuedTask> DequeueAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAsync(cancellationToken);
}
