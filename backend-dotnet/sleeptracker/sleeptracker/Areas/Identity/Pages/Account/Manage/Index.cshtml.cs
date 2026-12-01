// Areas/Identity/Pages/Account/Manage/Index.cshtml.cs — profil (cahier des charges 4.A, issue #32) : date de naissance,
// fuseau, objectif d'heures, objectif personnel et langue préférée. L'adresse courriel est affichée, pas modifiable.
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Account;
using sleeptracker.Services.Account;
using sleeptracker.Services.Identity;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class IndexModel(IAccountService account, IStringLocalizer<SharedResource> localizer) : PageModel
{
    public const string StatusKey = "AccountStatus";

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string Email { get; private set; } = string.Empty;
    public bool NeedsPersonalProfile { get; private set; }

    [TempData(Key = StatusKey)]
    public string? Status { get; set; }

    // Chaînes nullables : pas de [Required] implicite (message anglais), la validation est celle du service
    public class InputModel
    {
        public DateOnly? DateOfBirth { get; set; }
        public string? Timezone { get; set; } = TimeZoneCatalog.DefaultId;
        // Texte invariant ("7.5"), comme à l'inscription
        public string? TargetSleepHours { get; set; } = RegisterModel.FormatSleepHours(RegistrationRules.DefaultSleepHours);
        public string? Goal { get; set; }
        public string? PreferredLanguage { get; set; } = "fr";
    }

    public IEnumerable<SelectListItem> SleepHourOptions => RegisterModel.SleepHourChoices.Select(h =>
    {
        var value = RegisterModel.FormatSleepHours(h);
        return new SelectListItem(localizer["{0} hours", h.ToString("0.#", CultureInfo.CurrentCulture)], value,
            value == Input.TargetSleepHours);
    });

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
                             ?? throw new InvalidOperationException("Utilisateur connecté sans identifiant.");

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var profile = await account.GetProfileAsync(UserId, cancellationToken);
        if (profile is null) return NotFound();
        Email = profile.Email;
        NeedsPersonalProfile = profile.DateOfBirth is null || profile.TargetSleepHours is null || string.IsNullOrWhiteSpace(profile.Timezone) || string.IsNullOrWhiteSpace(profile.Goal);
        Input = new InputModel
        {
            DateOfBirth = profile.DateOfBirth, Timezone = profile.Timezone ?? TimeZoneCatalog.DefaultId,
            TargetSleepHours = RegisterModel.FormatSleepHours(profile.TargetSleepHours ?? RegistrationRules.DefaultSleepHours), Goal = profile.Goal,
            PreferredLanguage = profile.PreferredLanguage
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var hours = decimal.TryParse(Input.TargetSleepHours, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var h)
            ? h : (decimal?)null;
        var result = await account.UpdateProfileAsync(UserId,
            new UpdateProfileCommand(Input.DateOfBirth, Input.Timezone, hours, Input.Goal, Input.PreferredLanguage), cancellationToken);
        if (result.Status == ProfileSaveStatus.NotFound) return NotFound();
        if (result.Status == ProfileSaveStatus.InvalidInput)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError($"{nameof(Input)}.{error.Field}", error.MessageKey);
            Email = (await account.GetProfileAsync(UserId, cancellationToken))?.Email ?? string.Empty;
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return Page();
        }

        // Langue préférée : appliquée tout de suite, avec le même cookie que le sélecteur du header
        Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(Input.PreferredLanguage!)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, HttpOnly = true,
                Secure = Request.IsHttps, SameSite = SameSiteMode.Lax });
        Status = "profile-saved";
        return RedirectToPage();
    }
}
