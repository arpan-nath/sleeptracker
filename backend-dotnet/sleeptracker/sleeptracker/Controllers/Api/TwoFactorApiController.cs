// Controllers/Api/TwoFactorApiController.cs — double authentification du client React (issue #101), mêmes règles et mêmes
// messages que les pages Identity Manage/TwoFactorAuthentication, EnableAuthenticator et ShowRecoveryCodes (issue #50) :
// état, activation par QR code et premier code, codes de récupération, oubli du navigateur, désactivation, nouvelle clé.
// Tout passe par UserManager et SignInManager d'Identity, comme les pages Razor.
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.Areas.Identity.Pages.Account.Manage;
using sleeptracker.DTOs.Common;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api;

[Route("api/account/two-factor")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TwoFactorApiController(UserManager<AppUser> users, SignInManager<AppUser> signIn,
    ILogger<TwoFactorApiController> logger, IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    public sealed record TwoFactorState(bool Enabled, int RecoveryCodesLeft, bool MachineRemembered);
    public sealed record AuthenticatorSetupDto(string SharedKey, string QrSvg);
    public sealed record EnableRequest(string? Code);
    /// <summary>Codes à afficher une seule fois ; null quand d'anciens codes restent valides (réactivation).</summary>
    public sealed record RecoveryCodesDto(IReadOnlyList<string>? RecoveryCodes);

    [HttpGet]
    public async Task<ActionResult<TwoFactorState>> Get()
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null) return NotFound();
        // « Ce navigateur » : cookie de mémorisation d'Identity, joint par le client React (apiFetchWithSession)
        return new TwoFactorState(await users.GetTwoFactorEnabledAsync(user), await users.CountRecoveryCodesAsync(user),
            await signIn.IsTwoFactorClientRememberedAsync(user));
    }

    /// <summary>Clé et QR code de l'application ; une clé est créée au premier affichage, comme EnableAuthenticator.</summary>
    [HttpGet("authenticator")]
    public async Task<ActionResult<AuthenticatorSetupDto>> Authenticator()
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null) return NotFound();
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            var session = await SessionAsync();
            await users.ResetAuthenticatorKeyAsync(user);
            // La nouvelle clé change le tampon de sécurité : on garde la session de l'app qui configure la 2FA
            if (signIn.IsSignedIn(session)) await signIn.RefreshSignInAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user) ?? string.Empty;
        }
        return new AuthenticatorSetupDto(AuthenticatorSetup.FormatKey(key),
            AuthenticatorSetup.QrSvg(AuthenticatorSetup.Uri(user.Email ?? user.UserName ?? string.Empty, key)));
    }

    [HttpPost("enable")]
    public async Task<ActionResult<RecoveryCodesDto>> Enable(EnableRequest request)
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null) return NotFound();
        // Espaces et tirets acceptés (« 123 456 »)
        var code = (request.Code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
        FieldError? error = code.Length != 6 || !code.All(char.IsAsciiDigit)
            ? new(nameof(request.Code), "format", "Enter the 6-digit code shown in your app.")
            : !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code)
                ? new(nameof(request.Code), "invalid", "This code is not valid. Check the time on your phone and try the new code.")
                : null;
        if (error is not null)
            return UnprocessableProblem("Two-factor authentication was not turned on. Check the code below.", [error]);

        var session = await SessionAsync();
        await users.SetTwoFactorEnabledAsync(user, true);
        if (signIn.IsSignedIn(session)) await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Double authentification activée.");
        // Premiers codes seulement s'il n'en reste aucun (réactivation : les anciens restent valides)
        if (await users.CountRecoveryCodesAsync(user) > 0) return new RecoveryCodesDto(null);
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, TwoFactorAuthenticationModel.RecoveryCodeCount);
        return new RecoveryCodesDto(codes?.ToArray() ?? []);
    }

    [HttpPost("recovery-codes")]
    public async Task<ActionResult<RecoveryCodesDto>> RecoveryCodes()
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null) return NotFound();
        if (!await users.GetTwoFactorEnabledAsync(user)) return ConflictProblem("Two-factor authentication is off.");
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, TwoFactorAuthenticationModel.RecoveryCodeCount);
        logger.LogInformation("Nouveaux codes de récupération générés.");
        return new RecoveryCodesDto(codes?.ToArray() ?? []);
    }

    [HttpPost("disable")]
    public async Task<IActionResult> Disable()
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null) return NotFound();
        var session = await SessionAsync();
        await users.SetTwoFactorEnabledAsync(user, false);
        if (signIn.IsSignedIn(session)) await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Double authentification désactivée.");
        return NoContent();
    }

    /// <summary>Nouvelle clé : la 2FA est coupée jusqu'à la configuration de l'application avec cette clé.</summary>
    [HttpPost("reset")]
    public async Task<IActionResult> Reset()
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null) return NotFound();
        var session = await SessionAsync();
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        if (signIn.IsSignedIn(session)) await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Clé d'authentification réinitialisée.");
        return NoContent();
    }

    [HttpPost("forget-browser")]
    public async Task<IActionResult> ForgetBrowser()
    {
        if (await users.FindByIdAsync(UserId) is null) return NotFound();
        await signIn.ForgetTwoFactorClientAsync();
        return NoContent();
    }

    // Session de l'app (cookie Identity) envoyée avec la requête du client React, s'il y en a une
    private async Task<ClaimsPrincipal> SessionAsync() =>
        (await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Principal ?? new();
}
