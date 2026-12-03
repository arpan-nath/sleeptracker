using sleeptracker.DTOs.Common;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Identity;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Validation;

namespace sleeptracker.Services.Identity;

public sealed class RegistrationService(ApplicationDbContext db, UserManager<AppUser> users,
    ReferralService referrals, TimeProvider time, ILogger<RegistrationService> logger) : IRegistrationService
{
    public async Task<RegistrationResult> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();
        var input = command with { Email = command.Email?.Trim() ?? "", Goal = command.Goal?.Trim() ?? "" };
        var now = time.GetUtcNow().UtcDateTime;
        var errors = Validate(input, DateOnly.FromDateTime(now));
        if (errors.Count > 0) return new(null, errors);

        try
        {
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    // Nouvelle instance par tentative : aucune entité d'une transaction annulée n'est réutilisée.
                    var user = new AppUser
                    {
                        UserName = input.Email, Email = input.Email, DateOfBirth = input.DateOfBirth!.Value,
                        Timezone = input.Timezone, TargetSleepHours = input.TargetSleepHours!.Value, Goal = input.Goal,
                        Status = AccountStatus.Active, CreatedAt = now, UpdatedAt = now
                    };
                    var created = await users.CreateAsync(user, input.Password);
                    if (!created.Succeeded) return FromIdentity(created);
                    cancellationToken.ThrowIfCancellationRequested();
                    var role = await users.AddToRoleAsync(user, RegistrationRules.UserRole);
                    if (!role.Succeeded) return FromIdentity(role);
                    var referrer = await referrals.FindReferrerAsync(input.ReferralCode, user.NormalizedEmail, cancellationToken);
                    if (referrer is not null)
                    {
                        var signupDate = TimeZoneInfo.ConvertTimeFromUtc(now, EntryTime.Zone(input.Timezone));
                        db.Referrals.Add(new Referral
                        {
                            ReferrerUserId = referrer,
                            ReferredUserId = user.Id,
                            FirstEligibleDate = DateOnly.FromDateTime(signupDate)
                        });
                    }
                    db.CreditTransactions.Add(new CreditTransaction
                    {
                        UserId = user.Id, Type = CreditTransactionType.FreeGrant,
                        Amount = RegistrationRules.FreeCredits, Balance = RegistrationRules.FreeCredits,
                        ReferenceId = RegistrationRules.FreeCreditsReference, CreatedAt = now
                    });
                    db.UserPreferences.Add(new UserPreference
                    {
                        UserId = user.Id, AutomaticTheme = true,
                        PreferredLanguage = input.PreferredLanguage is "fr" or "en" or "es" ? input.PreferredLanguage : "fr"
                    });
                    await db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    logger.LogInformation("Nouveau compte créé avec {Credits} crédits offerts.", RegistrationRules.FreeCredits);
                    return new RegistrationResult(user.Id, Array.Empty<FieldError>());
                }
                finally
                {
                    // Le dispose de la transaction annule toute tentative non validée. Détacher aussi les
                    // entités empêche un SaveChanges ultérieur de persister une partie de cette tentative.
                    db.ChangeTracker.Clear();
                }
            });
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
        {
            logger.LogError(ex, "Échec de l'inscription, transaction annulée.");
            return new(null, [new("", "registration_failed", "Your account could not be created. Please try again in a moment.")]);
        }
    }

    private static RegistrationResult FromIdentity(IdentityResult result) => new(null,
        result.Errors.DistinctBy(e => e.Code).Select(e => new FieldError(e.Code switch
        {
            _ when e.Code.StartsWith("Password", StringComparison.Ordinal) => "Password",
            "DuplicateEmail" or "DuplicateUserName" or "InvalidEmail" or "InvalidUserName" => "Email",
            _ => ""
        }, e.Code, e.Description)).ToArray());

    public static IReadOnlyList<FieldError> Validate(RegisterAccountCommand c, DateOnly today, bool requireConsent = true, bool requirePersonalProfile = true)
    {
        var errors = new List<FieldError>();
        void Check(bool valid, string field, string code, string message)
        { if (!valid) errors.Add(new(field, code, message)); }
        Check(!string.IsNullOrWhiteSpace(c.Email), nameof(c.Email), "required", "Enter your email address.");
        if (!string.IsNullOrWhiteSpace(c.Email))
        {
            Check(new EmailAddressAttribute().IsValid(c.Email), nameof(c.Email), "invalid_email", "Enter a valid email address.");
            Check(c.Email.Length <= RegistrationRules.MaxEmailLength, nameof(c.Email), "too_long", "The email address cannot exceed 256 characters.");
        }
        Check(!string.IsNullOrEmpty(c.Password), nameof(c.Password), "required", "Choose a password.");
        if (!string.IsNullOrEmpty(c.Password))
            Check(c.Password.Length is >= RegistrationRules.MinPasswordLength and <= RegistrationRules.MaxPasswordLength,
                nameof(c.Password), "invalid_length", "The password must contain between 8 and 100 characters.");
        Check(!string.IsNullOrEmpty(c.ConfirmPassword), nameof(c.ConfirmPassword), "required", "Confirm your password.");
        if (!string.IsNullOrEmpty(c.ConfirmPassword))
            Check(c.ConfirmPassword == c.Password, nameof(c.ConfirmPassword), "password_mismatch", "The two passwords do not match.");
        if (requirePersonalProfile)
        {
            Check(c.DateOfBirth is not null, nameof(c.DateOfBirth), "required", "Enter your date of birth.");
            if (c.DateOfBirth is { } birth)
                Check(birth < today && birth >= new DateOnly(1900, 1, 1), nameof(c.DateOfBirth), "invalid_birth_date", "Enter a date of birth in the past.");
            Check(TimeZoneCatalog.IsKnown(c.Timezone), nameof(c.Timezone), "invalid_timezone", "Choose a time zone from the list.");
            Check(c.TargetSleepHours is { } hours && hours >= RegistrationRules.MinSleepHours
                && hours <= RegistrationRules.MaxSleepHours && hours % RegistrationRules.SleepHoursStep == 0,
                nameof(c.TargetSleepHours), "invalid_sleep_goal", "Choose your sleep goal, between 4 and 12 hours.");
            Check(!string.IsNullOrWhiteSpace(c.Goal), nameof(c.Goal), "required", "Describe your personal goal.");
            Check(c.Goal.Length <= RegistrationRules.MaxGoalLength, nameof(c.Goal), "too_long", "Your goal cannot exceed 500 characters.");
        }
        Check(!requireConsent || c.AcceptSleepDataProcessing, nameof(c.AcceptSleepDataProcessing), "consent_required",
            "You must accept that your sleep data is processed to create an account.");
        return errors.AsReadOnly();
    }
}
