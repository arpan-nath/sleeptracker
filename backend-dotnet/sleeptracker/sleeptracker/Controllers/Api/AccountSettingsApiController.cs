// Controllers/Api/AccountSettingsApiController.cs — réglages du compte pour le client React (issue #86) : mot de passe,
// export des données personnelles et suppression du compte. Mêmes règles et mêmes messages que les pages Identity
// Manage/ChangePassword et Manage/PersonalData, qui restent disponibles pour l'app Razor. La double authentification reste
// dans les pages Identity (écrans de connexion partagés).
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Account;
using sleeptracker.DTOs.Common;
using sleeptracker.Models;
using sleeptracker.Services.Account;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api;

[Route("api/account")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountSettingsApiController(
    IAccountService account,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    ILogger<AccountSettingsApiController> logger,
    IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    // Chaînes nullables : pas de [Required] implicite (message anglais), les contrôles sont faits ci-dessous
    public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? ConfirmPassword);
    public sealed record DeleteAccountRequest(string? Password, bool Confirm);

    /// <summary>Le compte a-t-il un mot de passe (sinon rien à changer, comme la page Identity) ?</summary>
    [HttpGet("password")]
    public async Task<IActionResult> GetPassword()
    {
        var user = await users.FindByIdAsync(UserId);
        return user is not null && await users.HasPasswordAsync(user) ? Ok(new { hasPassword = true }) : NotFound();
    }

    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null || !await users.HasPasswordAsync(user)) return NotFound();

        var errors = new List<FieldError>();
        if (string.IsNullOrEmpty(request.CurrentPassword))
            errors.Add(new(nameof(request.CurrentPassword), "required", "Enter your current password."));
        if (string.IsNullOrEmpty(request.NewPassword))
            errors.Add(new(nameof(request.NewPassword), "required", "Choose a password."));
        else if (request.NewPassword.Length is < RegistrationRules.MinPasswordLength or > RegistrationRules.MaxPasswordLength)
            errors.Add(new(nameof(request.NewPassword), "length", "The password must contain between 8 and 100 characters."));
        if (string.IsNullOrEmpty(request.ConfirmPassword))
            errors.Add(new(nameof(request.ConfirmPassword), "required", "Confirm your password."));
        else if (request.ConfirmPassword != request.NewPassword)
            errors.Add(new(nameof(request.ConfirmPassword), "mismatch", "The two passwords do not match."));
        if (errors.Count > 0) return NotChanged(errors);

        // Session lue avant le changement : après, son tampon de sécurité est périmé et le cookie serait refusé (et effacé).
        // Le client React ne joint ce cookie qu'à cet appel (apiFetchWithSession, issue #91).
        var session = await SessionAsync();
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword!, request.NewPassword!);
        if (!result.Succeeded)
        {
            // Erreurs de la politique Identity, déjà traduites (LocalizedIdentityErrorDescriber)
            return NotChanged(result.Errors.Select(e => e.Code == "PasswordMismatch"
                ? new FieldError(nameof(request.CurrentPassword), "incorrect", e.Description)
                : new FieldError(nameof(request.NewPassword), e.Code, e.Description)).ToList());
        }

        // Le mot de passe change le tampon de sécurité : on renouvelle le cookie de l'app (« vous restez connecté »)
        if (signIn.IsSignedIn(session)) await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Mot de passe changé.");
        return NoContent();
    }

    /// <summary>Export JSON de toutes les données de l'utilisateur (même fichier que la page Mes données).</summary>
    [HttpGet("personal-data")]
    [Produces("application/json")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        var file = await account.ExportAsync(UserId, cancellationToken);
        if (file is null) return NotFound();
        logger.LogInformation("Export des données personnelles.");
        return File(file.Content, "application/json", file.FileName);
    }

    /// <summary>Suppression du compte, confirmée par le mot de passe et la case à cocher ; ferme aussi la session de l'app.</summary>
    [HttpPost("deletion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(DeleteAccountRequest request, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(UserId);
        if (user is null) return NotFound();

        var errors = new List<FieldError>();
        if (string.IsNullOrEmpty(request.Password))
            errors.Add(new(nameof(request.Password), "required", "Enter your current password."));
        else if (!await users.CheckPasswordAsync(user, request.Password))
            errors.Add(new(nameof(request.Password), "incorrect", "This password is incorrect."));
        if (!request.Confirm)
            errors.Add(new(nameof(request.Confirm), "required", "Check this box to confirm the deletion."));
        if (errors.Count > 0)
            return UnprocessableProblem("Your account was not deleted. Check the fields marked below.", errors);

        switch (await account.DeleteAsync(user.Id, cancellationToken))
        {
            case AccountDeletionStatus.NotFound:
                return NotFound();
            case AccountDeletionStatus.AdministrativeAccount:
                return ConflictProblem("Ask a SuperAdmin to remove your administrative roles before deleting your account.");
            case AccountDeletionStatus.ArticleAuthor:
                return ConflictProblem("Your account has written articles: it cannot be deleted from this page. Contact an administrator.");
        }

        await signIn.SignOutAsync();
        return NoContent();
    }

    private IActionResult NotChanged(IReadOnlyList<FieldError> errors) =>
        UnprocessableProblem("Your password was not changed. Check the fields marked below.", errors);

    // Session de l'app (cookie Identity) envoyée avec la requête du client React, s'il y en a une
    private async Task<ClaimsPrincipal> SessionAsync() =>
        (await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Principal ?? new();
}
