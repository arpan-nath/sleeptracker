using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Writers;
using sleeptracker.Models.ViewModels.Writers;
using sleeptracker.Services.Writers;
using sleeptracker.Services.Identity;
namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
[Route("WriterApplications")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class WriterApplicationsController(
    IWriterApplicationService applications,
    IOptions<WriterApplicationOptions> options,
    IOptions<IdentityServerSettings> identityServer,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet("")]
    public IActionResult Index(bool uploadTooLarge = false) =>
        Redirect(ReactPageUrl() + (uploadTooLarge ? "?uploadTooLarge=true" : ""));
    [HttpPost(""),ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(string? motivation,IFormFile? cv,CancellationToken ct)
    {
        if(cv is null || cv.Length==0) ModelState.AddModelError("Cv",localizer["Choose a valid, unencrypted PDF CV."]);
        else if(cv.Length>options.Value.MaxCvBytes) ModelState.AddModelError("Cv",localizer["The CV exceeds the allowed size."]);
        if(ModelState.IsValid)
        {
            await using var stream=cv!.OpenReadStream();
            var result=await applications.SubmitAsync(UserId,motivation,cv.FileName,stream,ct);
            if(result.Status==WriterApplicationResult.Forbidden) return Forbid();
            // Refus métier (#65) : la page explique la situation (attente, délai après refus, limite atteinte)
            if(result.Status is WriterApplicationResult.Saved or WriterApplicationResult.AlreadySubmitted or WriterApplicationResult.AlreadyWriter
                or WriterApplicationResult.ReapplyTooSoon or WriterApplicationResult.LimitReached) return RedirectToAction(nameof(Index));
            foreach(var error in result.Errors) ModelState.AddModelError(error.Field,localizer[error.MessageKey]);
        }
        Response.StatusCode=400;
        return View("Index",await ModelAsync(motivation ?? "",ct));
    }
    private async Task<WriterApplicationViewModel> ModelAsync(string motivation,CancellationToken ct)
    {
        // Statut affiché et admissibilité issus de la même lecture (#65)
        var (latest,eligibility)=await applications.GetMineWithEligibilityAsync(UserId,ct);
        return new(latest,await applications.IsWriterAsync(UserId,ct),options.Value.MaxCvSizeMb,motivation,eligibility);
    }

    private string ReactPageUrl()
    {
        var reactOrigin = identityServer.Value.ReactOrigins.FirstOrDefault();
        return Uri.TryCreate(reactOrigin, UriKind.Absolute, out var origin)
               && (origin.Scheme == Uri.UriSchemeHttp || origin.Scheme == Uri.UriSchemeHttps)
            ? origin.GetLeftPart(UriPartial.Authority) + ApiAuth.ReactBasePath + "writer-application"
            : $"{Request.PathBase}{ApiAuth.ReactBasePath}writer-application";
    }
}
