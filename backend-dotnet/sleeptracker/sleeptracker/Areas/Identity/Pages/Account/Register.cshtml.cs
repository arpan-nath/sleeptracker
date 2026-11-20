// Areas/Identity/Pages/Account/Register.cshtml.cs — inscription (cahier des charges 4.A).
// Une seule transaction : utilisateur, rôle "User", 10 crédits offerts et préférences. Si une étape échoue, rien n'est créé.
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel(
    ApplicationDbContext db,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    IStringLocalizer<SharedResource> localizer,
    ILogger<RegisterModel> logger) : PageModel
{
    public const string UserRole = "User";
    public const int FreeCredits = 10;
    public const string FreeCreditsReference = "registration";

    public const decimal MinSleepHours = 4m;
    public const decimal MaxSleepHours = 12m;
    public const decimal SleepHoursStep = 0.5m;
    public const decimal DefaultSleepHours = 8m;
    public const int MaxGoalLength = 500;

    /// <summary>
    /// Valeur envoyée par le formulaire pour un objectif d'heures : invariante ("7.5"), toujours une décimale ("8.0").
    /// Les options, la valeur par défaut et la valeur réaffichée passent toutes par ici : elles se comparent donc
    /// à l'identique (un decimal garde son échelle : 4m + 0,5m + 0,5m s'écrit "5.0", alors que 5m s'écrit "5").
    /// </summary>
    public static string FormatSleepHours(decimal hours) => hours.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Choix de l'objectif d'heures : 4 à 12 h par pas de 0,5 h.</summary>
    public static IReadOnlyList<decimal> SleepHourChoices { get; } =
        Enumerable.Range(0, (int)((MaxSleepHours - MinSleepHours) / SleepHoursStep) + 1)
            .Select(i => MinSleepHours + i * SleepHoursStep)
            .ToList();

    /// <summary>Options de la liste « Objectif par nuit », la valeur du formulaire sélectionnée (8 h par défaut).</summary>
    public IEnumerable<SelectListItem> SleepHourOptions => SleepHourChoices.Select(h =>
    {
        var value = FormatSleepHours(h);
        return new SelectListItem(
            localizer["{0} hours", h.ToString("0.#", CultureInfo.CurrentCulture)],
            value,
            value == Input.TargetSleepHours);
    });

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>Message général (erreur qui ne concerne pas un champ précis).</summary>
    public string? FormError { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(256, ErrorMessage = "The email address cannot exceed 256 characters.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Choose a password.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "The password must contain between 8 and 100 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm your password.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your date of birth.")]
        public DateOnly? DateOfBirth { get; set; }

        [Required(ErrorMessage = "Choose your time zone.")]
        public string Timezone { get; set; } = TimeZoneCatalog.DefaultId;

        // Reçu en texte invariant ("7.5") : le binder décimal suivrait la culture de l'interface ("7,5" en français).
        [Required(ErrorMessage = "Choose your sleep goal, between 4 and 12 hours.")]
        public string TargetSleepHours { get; set; } = FormatSleepHours(DefaultSleepHours);

        [Required(ErrorMessage = "Describe your personal goal.")]
        [StringLength(MaxGoalLength, ErrorMessage = "Your goal cannot exceed 500 characters.")]
        public string Goal { get; set; } = string.Empty;

        // Consentement obligatoire. Aucune colonne ne l'enregistre (modèle de données à compléter).
        [Range(typeof(bool), "true", "true",
            ErrorMessage = "You must accept that your sleep data is processed to create an account.")]
        public bool AcceptSleepDataProcessing { get; set; }
    }

    public IActionResult OnGet()
    {
        if (signInManager.IsSignedIn(User))
            return LocalRedirect(AccountRedirect.Home(Url));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        // Un champ vide arrive à null (ConvertEmptyStringToNull) ; [Required] l'a déjà signalé
        Input.Email = Input.Email?.Trim() ?? string.Empty;
        Input.Goal = Input.Goal?.Trim() ?? string.Empty;

        // Règles qui ne s'expriment pas en attributs
        if (Input.DateOfBirth is { } birth
            && (birth >= DateOnly.FromDateTime(DateTime.UtcNow) || birth < new DateOnly(1900, 1, 1)))
            ModelState.AddModelError($"{nameof(Input)}.{nameof(Input.DateOfBirth)}", "Enter a date of birth in the past.");

        if (!string.IsNullOrEmpty(Input.Timezone) && !TimeZoneCatalog.IsKnown(Input.Timezone))
            ModelState.AddModelError($"{nameof(Input)}.{nameof(Input.Timezone)}", "Choose a time zone from the list.");

        var hours = ParseSleepHours(Input.TargetSleepHours);
        if (hours is not null)
            // Réaffichage (formulaire invalide) : même écriture que les options pour rester sélectionné
            Input.TargetSleepHours = FormatSleepHours(hours.Value);
        else if (!string.IsNullOrEmpty(Input.TargetSleepHours))
            ModelState.AddModelError($"{nameof(Input)}.{nameof(Input.TargetSleepHours)}",
                "Choose your sleep goal, between 4 and 12 hours.");

        if (!ModelState.IsValid)
            return Page();

        var now = DateTime.UtcNow;
        var user = new AppUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            DateOfBirth = Input.DateOfBirth!.Value,
            Timezone = Input.Timezone,
            TargetSleepHours = hours!.Value,
            Goal = Input.Goal,
            Status = AccountStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
            // L'inscription connecte l'utilisateur
            LastLoginAt = now
        };

        IdentityResult result;
        try
        {
            result = await CreateAccountAsync(user, now, cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
        {
            // Ex. rôle "User" absent de la base, ou courriel enregistré au même moment par une autre requête
            logger.LogError(ex, "Échec de l'inscription, transaction annulée.");
            db.ChangeTracker.Clear();
            FormError = "Your account could not be created. Please try again in a moment.";
            return Page();
        }

        if (!result.Succeeded)
        {
            db.ChangeTracker.Clear();
            foreach (var error in result.Errors.DistinctBy(e => e.Description))
                ModelState.AddModelError(FieldFor(error.Code), error.Description);
            return Page();
        }

        logger.LogInformation("Nouveau compte créé avec {Credits} crédits offerts.", FreeCredits);
        await signInManager.SignInAsync(user, isPersistent: false);
        return LocalRedirect(AccountRedirect.Home(Url));
    }

    private async Task<IdentityResult> CreateAccountAsync(AppUser user, DateTime now, CancellationToken cancellationToken)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var created = await userManager.CreateAsync(user, Input.Password);
            if (!created.Succeeded)
                return created;

            var inRole = await userManager.AddToRoleAsync(user, UserRole);
            if (!inRole.Succeeded)
                return inRole;

            db.CreditTransactions.Add(new CreditTransaction
            {
                UserId = user.Id,
                Type = CreditTransactionType.FreeGrant,
                Amount = FreeCredits,
                Balance = FreeCredits,
                ReferenceId = FreeCreditsReference,
                CreatedAt = now
            });
            db.UserPreferences.Add(new UserPreference
            {
                UserId = user.Id,
                PreferredLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                AutomaticTheme = true
            });
            await db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return IdentityResult.Success;
        });
    }

    private static decimal? ParseSleepHours(string? value) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var h)
        && h >= MinSleepHours && h <= MaxSleepHours && h % SleepHoursStep == 0
            ? h
            : null;

    // Erreurs d'Identity rattachées au champ concerné (le courriel sert aussi de nom d'utilisateur)
    private static string FieldFor(string code) => code switch
    {
        _ when code.StartsWith("Password", StringComparison.Ordinal) => $"{nameof(Input)}.{nameof(InputModel.Password)}",
        "DuplicateEmail" or "DuplicateUserName" or "InvalidEmail" or "InvalidUserName"
            => $"{nameof(Input)}.{nameof(InputModel.Email)}",
        _ => string.Empty
    };
}
