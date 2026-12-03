using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services;

internal static class EntryTime
{
    public static async Task<TimeZoneInfo> ProfileZoneAsync(
        ApplicationDbContext db, string userId, CancellationToken cancellationToken) =>
        Zone(await db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => user.Timezone).SingleOrDefaultAsync(cancellationToken));

    public static TimeZoneInfo Zone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    public static DateOnly BedtimeDate(DateOnly wakeDate, TimeOnly bedtime, TimeOnly wakeTime) =>
        bedtime >= wakeTime && wakeDate > DateOnly.MinValue ? wakeDate.AddDays(-1) : wakeDate;

    public static (DateTimeOffset Bedtime, DateTimeOffset WakeTime) DisplayNight(
        DateOnly wakeDate, TimeOnly bedtime, TimeOnly wakeTime, string recordedZone, TimeZoneInfo displayZone)
    {
        var source = Zone(recordedZone);
        return (Display(BedtimeDate(wakeDate, bedtime, wakeTime), bedtime, source, displayZone),
            Display(wakeDate, wakeTime, source, displayZone));
    }

    public static DateTimeOffset Display(DateOnly date, TimeOnly time, TimeZoneInfo source, TimeZoneInfo destination)
    {
        var local = date.ToDateTime(time);
        // Une heure inexistante avance du saut d'heure. Une heure répétée utilise l'heure standard (.NET).
        if (source.IsInvalidTime(local))
            local += source.GetUtcOffset(local.AddDays(1)) - source.GetUtcOffset(local.AddDays(-1));
        var utc = TimeZoneInfo.ConvertTimeToUtc(local, source);
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(utc), destination);
    }
}
