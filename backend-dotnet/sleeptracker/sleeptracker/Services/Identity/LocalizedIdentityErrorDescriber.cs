// Services/Identity/LocalizedIdentityErrorDescriber.cs — messages d'erreur d'Identity en FR / EN / ES.
// Les textes anglais sont les clés de Resources/SharedResource.{fr,en,es}.resx.
// Seuls les messages des pages de l'app (inscription, connexion) sont traduits ; les autres gardent le texte d'Identity.
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace sleeptracker.Services.Identity;

public sealed class LocalizedIdentityErrorDescriber(IStringLocalizer<SharedResource> localizer) : IdentityErrorDescriber
{
    private IdentityError Error(string code, string key, params object[] args) =>
        new() { Code = code, Description = localizer[key, args] };

    public override IdentityError DefaultError() =>
        Error(nameof(DefaultError), "An unexpected error occurred. Please try again.");

    public override IdentityError ConcurrencyFailure() =>
        Error(nameof(ConcurrencyFailure), "This account was modified at the same time. Please try again.");

    // Le courriel sert aussi de nom d'utilisateur : même message pour les deux doublons.
    public override IdentityError DuplicateEmail(string email) =>
        Error(nameof(DuplicateEmail), "An account already exists with this email address.");

    public override IdentityError DuplicateUserName(string userName) =>
        Error(nameof(DuplicateUserName), "An account already exists with this email address.");

    public override IdentityError InvalidEmail(string? email) =>
        Error(nameof(InvalidEmail), "Enter a valid email address.");

    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName), "Enter a valid email address.");

    public override IdentityError PasswordMismatch() =>
        Error(nameof(PasswordMismatch), "Incorrect password.");

    public override IdentityError InvalidToken() =>
        Error(nameof(InvalidToken), "This link is invalid or has expired.");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), "The password must contain at least {0} characters.", length);

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Error(nameof(PasswordRequiresUniqueChars), "The password must use at least {0} different characters.", uniqueChars);

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Error(nameof(PasswordRequiresNonAlphanumeric), "The password must contain at least one symbol, for example ! or ?.");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "The password must contain at least one digit.");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "The password must contain at least one lowercase letter.");

    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), "The password must contain at least one uppercase letter.");
}
