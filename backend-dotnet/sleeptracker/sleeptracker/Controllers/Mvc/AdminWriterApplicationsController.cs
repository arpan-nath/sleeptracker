using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Writers;
using sleeptracker.Enums;
using sleeptracker.Services.Writers;
namespace sleeptracker.Controllers;

[Authorize(Policy=WriterReviewAccess.Policy)]
[Route("Admin/WriterApplications")]
[sleeptracker.Filters.AdminListContext("search", "status", "page")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminWriterApplicationsController(IWriterApplicationService applications,IStringLocalizer<SharedResource> localizer) : Controller
{
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet("")]
    public async Task<IActionResult> Index(int page=1,CancellationToken ct=default,string? search=null,WriterApplicationStatus? status=null)
    {
        if (!ModelState.IsValid || (status.HasValue && !Enum.IsDefined(status.Value))) return BadRequest();
        return View(await applications.GetListAsync(page,ct,search,status));
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var application=await applications.GetAsync(id,ct);
        return application is null ? NotFound() : View(application);
    }
    /// <summary>Confirmation avant d'accepter (issue #64) : la décision donne un rôle, supprime le CV et ne s'annule pas.</summary>
    [HttpGet("{id:int}/accept")]
    public async Task<IActionResult> Accept(int id,CancellationToken ct)
    {
        var application=await applications.GetAsync(id,ct);
        if(application is null) return NotFound();
        if(application.Status!=WriterApplicationStatus.Pending || application.UserId==ActorId) return RedirectToAction(nameof(Details),new {id});
        return View(application);
    }
    [HttpGet("{id:int}/cv")]
    public async Task<IActionResult> Cv(int id,CancellationToken ct)
    {
        var content=await applications.GetCvAsync(ActorId,id,ct);
        if(content is null) return NotFound();
        Response.Headers["X-Content-Type-Options"]="nosniff";
        Response.Headers["Content-Security-Policy"]="sandbox";
        return File(content,"application/pdf",$"candidature-{id}-cv.pdf");
    }
    [HttpPost("{id:int}/decision"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int id,bool? accepted,string? reason,CancellationToken ct)
    {
        if(!ModelState.IsValid || accepted is null) return BadRequest();
        var result=await applications.DecideAsync(ActorId,id,accepted.Value,reason,ct);
        if(result.Status==WriterApplicationResult.Forbidden) return Forbid();
        if(result.Status==WriterApplicationResult.NotFound) return NotFound();
        if(result.Status is WriterApplicationResult.Saved or WriterApplicationResult.AlreadyDecided) return RedirectToAction(nameof(Details),new {id});
        foreach(var error in result.Errors) ModelState.AddModelError(error.Field,localizer[error.MessageKey]);
        ViewData["Reason"]=reason;Response.StatusCode=400;
        return View("Details",await applications.GetAsync(id,ct));
    }
}
