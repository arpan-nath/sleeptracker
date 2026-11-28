// Services/Reports/ReportTime.cs — date de génération d'un rapport dans le fuseau de l'utilisateur (AppUser.Timezone),
// avec repli sur UTC, comme UserClock.
namespace sleeptracker.Services.Reports;

internal static class ReportTime
{
    public static TimeZoneInfo Zone(string? timezone)
    {
        if (string.IsNullOrWhiteSpace(timezone)) return TimeZoneInfo.Utc;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timezone);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    public static DateTime ToLocal(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
}
