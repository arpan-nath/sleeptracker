using sleeptracker.DTOs.Identity;

namespace sleeptracker.Services.Identity;

public interface IRegistrationService
{
    // Ne connecte pas l'utilisateur et ne dépend pas d'une session HTTP.
    Task<RegistrationResult> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken = default);
}
