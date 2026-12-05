using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.Areas.Identity.Pages.Account;
using sleeptracker.DTOs.Account;
using sleeptracker.Services.Account;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api;

[Route("api/account/profile")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountProfileApiController(
    IAccountService account,
    IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    [HttpGet]
    public async Task<ActionResult<ProfilePageDto>> Get(CancellationToken cancellationToken)
    {
        var profile = await account.GetProfileAsync(UserId, cancellationToken);
        if (profile is null) return NotFound();

        var needsPersonalProfile = profile.DateOfBirth is null || profile.TargetSleepHours is null
            || string.IsNullOrWhiteSpace(profile.Timezone) || string.IsNullOrWhiteSpace(profile.Goal);
        return Ok(new ProfilePageDto(
            profile,
            needsPersonalProfile,
            TimeZoneCatalog.All,
            RegisterModel.SleepHourChoices,
            TimeZoneCatalog.DefaultId,
            RegistrationRules.DefaultSleepHours,
            RegistrationRules.MaxGoalLength));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateProfileCommand command, CancellationToken cancellationToken)
    {
        var result = await account.UpdateProfileAsync(UserId, command, cancellationToken);
        if (result.Status == ProfileSaveStatus.NotFound) return NotFound();
        if (result.Status == ProfileSaveStatus.InvalidInput)
            return UnprocessableProblem("Your profile was not saved. Check the fields marked below.", result.Errors);

        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(command.PreferredLanguage!)),
            new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax
            });

        return NoContent();
    }
}
