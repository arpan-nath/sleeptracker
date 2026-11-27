// Services/UserClock.cs — « aujourd'hui » dans AppUser.Timezone (identifiant IANA), avec repli sur UTC.
// TimeProvider rend l'heure remplaçable dans les tests.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services;

public class UserClock(ApplicationDbContext db, TimeProvider time, ILogger<UserClock> logger) : IUserClock
{
    public async Task<DateOnly> GetTodayAsync(string userId, CancellationToken cancellationToken = default)
    {
        var timezone = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Timezone)
            .SingleOrDefaultAsync(cancellationToken);

        var zone = TimeZoneInfo.Utc;
        if (!string.IsNullOrWhiteSpace(timezone))
        {
            try
            {
                zone = TimeZoneInfo.FindSystemTimeZoneById(timezone);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                logger.LogWarning("Fuseau horaire inconnu « {Timezone} » : date calculée en UTC.", timezone);
            }
        }

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);
    }
}
