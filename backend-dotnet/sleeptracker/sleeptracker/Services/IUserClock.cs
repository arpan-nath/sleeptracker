// Services/IUserClock.cs — date du jour dans le fuseau horaire de l'utilisateur (AppUser.Timezone).
namespace sleeptracker.Services;

public interface IUserClock
{
    /// <summary>« Aujourd'hui » pour l'utilisateur ; UTC si son fuseau est inconnu du système.</summary>
    Task<DateOnly> GetTodayAsync(string userId, CancellationToken cancellationToken = default);
}
