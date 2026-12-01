// Services/Sleep/NaturalEntry/NaturalEntryService.cs — saisie en langage naturel (#58) : phrase → proposition vérifiée.
// N'enregistre rien et ne débite aucun crédit : la proposition préremplit le formulaire, que l'utilisateur vérifie
// puis enregistre par l'enregistrement normal (ISleepTrackingService.SaveAsync), qui recalcule le score.
using System.Threading.RateLimiting;

namespace sleeptracker.Services.Sleep.NaturalEntry;

public interface INaturalEntryService
{
    /// <summary>Faux si aucun fournisseur d'IA n'est configuré (la zone de saisie est alors masquée).</summary>
    bool IsAvailable { get; }

    Task<NaturalEntryResult> ParseAsync(string userId, string? sentence, CancellationToken cancellationToken = default);
}

public sealed class NaturalEntryService(
    INaturalEntryParser parser, NaturalEntryGate gate, IUserClock userClock, ILogger<NaturalEntryService> logger) : INaturalEntryService
{
    public bool IsAvailable => parser.IsAvailable;

    public async Task<NaturalEntryResult> ParseAsync(string userId, string? sentence, CancellationToken cancellationToken = default)
    {
        if (!parser.IsAvailable) return new(NaturalEntryStatus.Unavailable);
        var text = NaturalEntryValidator.Normalize(sentence);
        if (text.Length == 0) return new(NaturalEntryStatus.Empty);
        if (text.Length > NaturalEntryValidator.MaxSentenceLength) return new(NaturalEntryStatus.TooLong);

        using var permit = gate.TryEnter(userId);
        if (permit is null) return new(NaturalEntryStatus.Limited);

        // « Aujourd'hui » dans le fuseau de l'utilisateur : seule donnée transmise avec la phrase
        var today = await userClock.GetTodayAsync(userId, cancellationToken);
        NaturalEntryCandidate candidate;
        try
        {
            candidate = await parser.ParseAsync(text, today, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Ni la phrase ni le message de l'exception ne sont journalisés (texte personnel)
            logger.LogWarning("Saisie en langage naturel : analyse échouée ({Type}).", ex.GetType().Name);
            return new(NaturalEntryStatus.Failed);
        }

        var draft = NaturalEntryValidator.Validate(candidate, today, text);
        return draft.HasValues
            ? new(NaturalEntryStatus.Proposed, draft, parser.IsDemo)
            : new(NaturalEntryStatus.NothingFound, IsDemo: parser.IsDemo);
    }
}

/// <summary>
/// Limites de la saisie en langage naturel (singleton) : <see cref="PermitsPerWindow"/> analyses par utilisateur sur
/// <see cref="Window"/>, et une seule analyse à la fois pour toute l'app (un modèle local ne traite qu'une demande
/// à la fois ; une demande de plus est refusée tout de suite plutôt que mise en attente).
/// </summary>
public sealed class NaturalEntryGate : IDisposable
{
    public const int PermitsPerWindow = 10;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    private readonly PartitionedRateLimiter<string> _perUser;
    private readonly SemaphoreSlim _model = new(1, 1);

    public NaturalEntryGate() : this(PermitsPerWindow, Window) { }

    public NaturalEntryGate(int permitsPerWindow, TimeSpan window) =>
        _perUser = PartitionedRateLimiter.Create<string, string>(userId => RateLimitPartition.GetFixedWindowLimiter(userId,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerWindow, Window = window, QueueLimit = 0 }));

    /// <summary>Jeton à libérer après l'analyse, ou null si l'utilisateur a atteint sa limite ou si une analyse est en cours.</summary>
    public IDisposable? TryEnter(string userId)
    {
        // Modèle occupé : refus sans entamer la limite de l'utilisateur
        if (!_model.Wait(0)) return null;
        using var lease = _perUser.AttemptAcquire(userId);
        if (lease.IsAcquired) return new Release(_model);
        _model.Release();
        return null;
    }

    public void Dispose()
    {
        _perUser.Dispose();
        _model.Dispose();
    }

    private sealed class Release(SemaphoreSlim semaphore) : IDisposable
    {
        private int _released;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0) semaphore.Release();
        }
    }
}
