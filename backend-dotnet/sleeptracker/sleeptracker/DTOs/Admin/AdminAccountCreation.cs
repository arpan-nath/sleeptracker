using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Identity;
namespace sleeptracker.DTOs.Admin;

public sealed record AdminAccountCreationResult(string? UserId, bool Forbidden, IReadOnlyList<FieldError> Errors);
public sealed record AdminAccountCreationCommand(RegisterAccountCommand Account, IReadOnlyList<string> Roles)
{
    public override string ToString() => nameof(AdminAccountCreationCommand);
}
