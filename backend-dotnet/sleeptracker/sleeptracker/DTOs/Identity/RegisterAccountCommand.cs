namespace sleeptracker.DTOs.Identity;

// Contrat indépendant de Razor : les champs requis et les règles sont validés par le service.
public sealed record RegisterAccountCommand(
    string Email, string Password, string ConfirmPassword, DateOnly? DateOfBirth,
    string Timezone, decimal? TargetSleepHours, string Goal, bool AcceptSleepDataProcessing,
    string PreferredLanguage = "fr", string? ReferralCode = null)
{
    // Empêche la représentation automatique d'un record d'exposer les mots de passe dans les journaux.
    public override string ToString() => nameof(RegisterAccountCommand);
}
