using sleeptracker.DTOs.Common;

namespace sleeptracker.DTOs.Identity;

public sealed record RegistrationResult(string? UserId, IReadOnlyList<FieldError> Errors)
{
    public bool Succeeded => UserId is not null && Errors.Count == 0;
}
