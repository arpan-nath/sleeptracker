// Areas/Identity/Pages/Account/Register.cshtml.cs — inscription (cahier des charges 4.A).
// Une seule transaction : utilisateur, rôle "User", 10 crédits offerts et préférences. Si une étape échoue, rien n'est créé.
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Localization;
using sleeptracker.Models;
using sleeptracker.DTOs.Identity;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel(
    IRegistrationService registration,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    IStringLocalizer<SharedResource> localizer,
    ILogger<RegisterModel> logger) : PageModel
{
    public const string UserRole = RegistrationRules.UserRole;
    public const int FreeCredits = RegistrationRules.FreeCredits;
    public const string FreeCreditsReference = RegistrationRules.FreeCreditsReference;

    public const decimal MinSleepHours = RegistrationRules.MinSleepHours;
    public const decimal MaxSleepHours = RegistrationRules.MaxSleepHours;
    public const decimal SleepHoursStep = RegistrationRules.SleepHoursStep;
    public const decimal DefaultSleepHours = RegistrationRules.DefaultSleepHours;
    public const int MaxGoalLength = RegistrationRules.MaxGoalLength;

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
        [StringLength(RegistrationRules.MaxEmailLength, ErrorMessage = "The email address cannot exceed 256 characters.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Choose a password.")]
        [StringLength(RegistrationRules.MaxPasswordLength, MinimumLength = RegistrationRules.MinPasswordLength, ErrorMessage = "The password must contain between 8 and 100 characters.")]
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

        public string? ReferralCode { get; set; }
    }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet(string? referral = null)
    {
        if (signInManager.IsSignedIn(User))
            return LocalRedirect(AccountRedirect.LocalOrHome(Url, ReturnUrl, User));
        Input.ReferralCode = referral?.Length <= ReferralService.MaxCodeLength ? referral : null;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        // Un champ vide arrive à null (ConvertEmptyStringToNull) ; [Required] l'a déjà signalé
        Input.Email = Input.Email?.Trim() ?? string.Empty;
        Input.Goal = Input.Goal?.Trim() ?? string.Empty;

        var hours = ParseSleepHours(Input.TargetSleepHours);
        if (hours is not null)
            // Réaffichage (formulaire invalide) : même écriture que les options pour rester sélectionné
            Input.TargetSleepHours = FormatSleepHours(hours.Value);
        else if (!string.IsNullOrEmpty(Input.TargetSleepHours))
            ModelState.AddModelError($"{nameof(Input)}.{nameof(Input.TargetSleepHours)}",
                "Choose your sleep goal, between 4 and 12 hours.");

        if (!ModelState.IsValid)
            return Page();

        var result = await registration.RegisterAsync(new RegisterAccountCommand(
            Input.Email, Input.Password, Input.ConfirmPassword, Input.DateOfBirth, Input.Timezone,
            hours, Input.Goal, Input.AcceptSleepDataProcessing,
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, Input.ReferralCode), cancellationToken);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                if (string.IsNullOrEmpty(error.Field)) FormError = error.MessageKey;
                else ModelState.AddModelError($"{nameof(Input)}.{error.Field}", error.MessageKey);
            return Page();
        }

        // L'authentification et la redirection restent propres à l'interface Razor.
        var user = await userManager.FindByIdAsync(result.UserId!)
            ?? throw new InvalidOperationException("Le compte créé est introuvable.");
        await signInManager.SignInAsync(user, isPersistent: false);
        user.LastLoginAt = DateTime.UtcNow;
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded) logger.LogWarning("Dernière connexion non enregistrée après inscription.");
        return LocalRedirect(AccountRedirect.LocalOrHome(Url, ReturnUrl, await signInManager.CreateUserPrincipalAsync(user)));
    }

    private static decimal? ParseSleepHours(string? value) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var h)
            ? h
            : null;

}
