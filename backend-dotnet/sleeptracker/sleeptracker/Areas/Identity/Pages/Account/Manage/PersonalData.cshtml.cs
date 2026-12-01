// Areas/Identity/Pages/Account/Manage/PersonalData.cshtml.cs — « Mes données » (cahier des charges 8, issue #32) :
// export JSON de toutes les données de l'utilisateur, et suppression du compte confirmée par le mot de passe.
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.DTOs.Account;
using sleeptracker.Models;
using sleeptracker.Services.Account;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class PersonalDataModel(
    IAccountService account,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    ILogger<PersonalDataModel> logger) : PageModel
{
    public const string DeletedKey = "AccountDeleted";

    [BindProperty]
    public DeleteInput Input { get; set; } = new();

    /// <summary>Message général de la suppression (compte auteur d'articles).</summary>
    public string? DeleteError { get; private set; }

    public class DeleteInput
    {
        // Nullable : pas de [Required] implicite (message anglais), le contrôle est fait ci-dessous
        public string? Password { get; set; }
        public bool Confirm { get; set; }
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
                             ?? throw new InvalidOperationException("Utilisateur connecté sans identifiant.");

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostDownloadAsync(CancellationToken cancellationToken)
    {
        var file = await account.ExportAsync(UserId, cancellationToken);
        if (file is null) return NotFound();
        logger.LogInformation("Export des données personnelles.");
        return File(file.Content, "application/json", file.FileName);
    }

    public async Task<IActionResult> OnPostDeleteAsync(CancellationToken cancellationToken)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();

        if (string.IsNullOrEmpty(Input.Password))
            ModelState.AddModelError("Input.Password", "Enter your current password.");
        else if (!await users.CheckPasswordAsync(user, Input.Password))
            ModelState.AddModelError("Input.Password", "This password is incorrect.");
        if (!Input.Confirm)
            ModelState.AddModelError("Input.Confirm", "Check this box to confirm the deletion.");
        if (!ModelState.IsValid) return Invalid();

        var status = await account.DeleteAsync(user.Id, cancellationToken);
        if (status == AccountDeletionStatus.NotFound) return NotFound();
        if (status == AccountDeletionStatus.AdministrativeAccount)
        {
            DeleteError = "Ask a SuperAdmin to remove your administrative roles before deleting your account.";
            return Invalid();
        }
        if (status == AccountDeletionStatus.ArticleAuthor)
        {
            DeleteError = "Your account has written articles: it cannot be deleted from this page. Contact an administrator.";
            return Invalid();
        }

        await signIn.SignOutAsync();
        TempData[DeletedKey] = true;
        return LocalRedirect("~/");
    }

    private PageResult Invalid()
    {
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        Input = new DeleteInput();
        return Page();
    }
}
