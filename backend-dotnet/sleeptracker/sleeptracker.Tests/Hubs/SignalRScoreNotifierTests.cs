// SignalRScoreNotifier : les scores recalculés vont aux seules connexions de l'utilisateur concerné.
using Microsoft.AspNetCore.SignalR;
using sleeptracker.DTOs.Scoring;
using sleeptracker.Hubs;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Tests.Hubs;

public class SignalRScoreNotifierTests
{
    private sealed class RecordingProxy(string target, List<(string Target, string Method, object?[] Args)> sent) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            sent.Add((target, method, args));
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingClients : IHubClients
    {
        public List<(string Target, string Method, object?[] Args)> Sent { get; } = [];
        private IClientProxy P(string target) => new RecordingProxy(target, Sent);

        public IClientProxy All => P("all");
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => P("all-except");
        public IClientProxy Client(string connectionId) => P($"client:{connectionId}");
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => P("clients");
        public IClientProxy Group(string groupName) => P($"group:{groupName}");
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => P("group-except");
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => P("groups");
        public IClientProxy User(string userId) => P($"user:{userId}");
        public IClientProxy Users(IReadOnlyList<string> userIds) => P("users");
    }

    private sealed class FakeHubContext : IHubContext<ScoreHub>
    {
        public RecordingClients Recorder { get; } = new();
        public IHubClients Clients => Recorder;
        public IGroupManager Groups => throw new NotSupportedException();
    }

    private static readonly ScoreUpdatedMessage Message =
        new(new DateOnly(2026, 1, 15), 85, 40, 30, 15, 0, new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Les_scores_vont_a_l_utilisateur_concerne_seulement()
    {
        var hub = new FakeHubContext();

        await new SignalRScoreNotifier(hub).ScoreUpdatedAsync("user-1", [Message]);

        var sent = Assert.Single(hub.Recorder.Sent);
        Assert.Equal(("user:user-1", ScoreHub.ScoreUpdated), (sent.Target, sent.Method));
        var payload = Assert.IsAssignableFrom<IReadOnlyList<ScoreUpdatedMessage>>(Assert.Single(sent.Args));
        Assert.Equal(Message, Assert.Single(payload));
    }

    [Fact]
    public async Task Aucune_liste_vide_n_est_envoyee()
    {
        var hub = new FakeHubContext();

        await new SignalRScoreNotifier(hub).ScoreUpdatedAsync("user-1", []);

        Assert.Empty(hub.Recorder.Sent);
    }

    [Fact]
    public void Le_hub_exige_une_connexion()
    {
        Assert.NotEmpty(typeof(ScoreHub).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: true));
        Assert.Equal("/hubs/score", ScoreHub.Path);
    }
}
