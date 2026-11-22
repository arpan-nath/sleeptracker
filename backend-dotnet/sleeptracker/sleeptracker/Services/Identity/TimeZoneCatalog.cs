// Services/Identity/TimeZoneCatalog.cs — fuseaux horaires IANA proposés à l'inscription (AppUser.Timezone).
// Sous Windows, les identifiants système sont convertis en IANA ; la liste ne dépend pas de l'horloge.
namespace sleeptracker.Services.Identity;

public sealed record TimeZoneOption(string Id, string Label);

public static class TimeZoneCatalog
{
    public const string DefaultId = "America/Toronto";

    private static readonly Lazy<IReadOnlyList<TimeZoneOption>> Options = new(Build);

    public static IReadOnlyList<TimeZoneOption> All => Options.Value;

    public static bool IsKnown(string? id) =>
        id is not null && All.Any(o => string.Equals(o.Id, id, StringComparison.Ordinal));

    private static IReadOnlyList<TimeZoneOption> Build() =>
        TimeZoneInfo.GetSystemTimeZones()
            .Select(tz => (Zone: tz, Id: tz.HasIanaId ? tz.Id
                : TimeZoneInfo.TryConvertWindowsIdToIanaId(tz.Id, out var iana) ? iana : null))
            .Where(x => x.Id is not null && x.Id.Contains('/') && !x.Id.StartsWith("Etc/", StringComparison.Ordinal))
            .GroupBy(x => x.Id!, StringComparer.Ordinal)
            .Select(g => new TimeZoneOption(g.Key, $"{g.Key.Replace('_', ' ')} (UTC{Offset(g.First().Zone.BaseUtcOffset)})"))
            .OrderBy(o => o.Id, StringComparer.Ordinal)
            .ToList();

    // Décalage standard (hors heure d'été), avec le vrai signe moins
    private static string Offset(TimeSpan offset) =>
        $"{(offset < TimeSpan.Zero ? "−" : "+")}{offset.Duration():hh\\:mm}";
}
