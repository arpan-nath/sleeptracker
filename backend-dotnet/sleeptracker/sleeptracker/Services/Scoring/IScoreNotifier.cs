// Services/Scoring/IScoreNotifier.cs — prévient l'utilisateur que des scores ont été recalculés.
using sleeptracker.DTOs.Scoring;

namespace sleeptracker.Services.Scoring;

public interface IScoreNotifier
{
    /// <summary>Scores recalculés de l'utilisateur, triés par date. Envoyés à cet utilisateur seulement.</summary>
    Task ScoreUpdatedAsync(string userId, IReadOnlyList<ScoreUpdatedMessage> scores, CancellationToken cancellationToken = default);
}

/// <summary>Ne prévient personne : remplacé par la diffusion en temps réel (SignalR).</summary>
public sealed class NullScoreNotifier : IScoreNotifier
{
    public Task ScoreUpdatedAsync(string userId, IReadOnlyList<ScoreUpdatedMessage> scores, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
