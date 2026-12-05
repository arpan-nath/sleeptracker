using sleeptracker.Services.Identity;

namespace sleeptracker.DTOs.Account;

/// <summary>Valeurs nécessaires à l’écran React du profil, fournies par les mêmes catalogues que l’inscription MVC.</summary>
public sealed record ProfilePageDto(
    ProfileDto Profile,
    bool NeedsPersonalProfile,
    IReadOnlyList<TimeZoneOption> TimeZones,
    IReadOnlyList<decimal> SleepHours,
    string DefaultTimeZone,
    decimal DefaultSleepHours,
    int MaxGoalLength);
