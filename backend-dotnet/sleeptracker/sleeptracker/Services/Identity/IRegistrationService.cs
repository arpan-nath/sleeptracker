using sleeptracker.DTOs.Identity;
using sleeptracker.Services.Validation;

namespace sleeptracker.Services.Identity;

public sealed record RegistrationResult(string? UserId, IReadOnlyList<FieldError> Errors)
{
    public bool Succeeded => UserId is not null && Errors.Count == 0;
}

public interface IRegistrationService
{
    // Ne connecte pas l'utilisateur et ne dépend pas d'une session HTTP.
    Task<RegistrationResult> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken = default);
}

public static class RegistrationRules
{
    public const string UserRole = "User";
    public const int FreeCredits = 10;
    public const string FreeCreditsReference = "registration";
    public const decimal MinSleepHours = 4m;
    public const decimal MaxSleepHours = 12m;
    public const decimal SleepHoursStep = 0.5m;
    public const decimal DefaultSleepHours = 8m;
    public const int MaxGoalLength = 500;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 100;
    public const int MaxEmailLength = 256;
}
