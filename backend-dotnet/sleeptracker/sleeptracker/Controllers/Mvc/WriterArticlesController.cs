using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Articles;
using sleeptracker.Enums;
using sleeptracker.Models.ViewModels.AdminArticles;
using sleeptracker.Services;
namespace sleeptracker.Controllers;

[Authorize(Roles = "Redacteur", Policy = "UserSpace")]
[Route("Writer/Articles")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WriterArticlesController(IWriterArticleService writers, IAdminArticleService articles,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await writers.GetMineAsync(UserId, ct));
    [HttpGet("new")]
    public async Task<IActionResult> Create(CancellationToken ct) => View("Edit", new ArticleEditorViewModel(null, new(), await articles.GetTypesAsync(ct)));
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var article = await writers.GetOwnAsync(UserId, id, ct);
        return article is null ? NotFound() : View(article);
    }
    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var a = await writers.GetOwnAsync(UserId, id, ct);
        if (a is null) return NotFound();
        if (a.Status is ArticleStatus.Submitted or ArticleStatus.Published) return RedirectToAction(nameof(Details), new { id });
        return View(new ArticleEditorViewModel(id, new ArticleInputModel { Title=a.Title, Slug=a.Slug, TypeId=a.TypeId,
            Summary=a.Summary, Body=a.Body, CoverImageUrl=a.CoverImageUrl, TagsText=string.Join(", ",a.Tags) }, await articles.GetTypesAsync(ct)));
    }
    [HttpPost("new"), ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind(Prefix="Form")] ArticleInputModel form, CancellationToken ct) => SaveAsync(null,form,ct);
    [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, [Bind(Prefix="Form")] ArticleInputModel form, CancellationToken ct) => SaveAsync(id,form,ct);
    private async Task<IActionResult> SaveAsync(int? id, ArticleInputModel form, CancellationToken ct)
    {
        if (id is not null && await writers.GetOwnAsync(UserId,id.Value,ct) is null) return NotFound();
        if (ModelState.IsValid)
        {
            var result=await writers.SaveWriterAsync(UserId,form.ToCommand(id),ct);
            if(result.Status==ArticleSaveStatus.Forbidden) return Forbid();
            if(result.Status==ArticleSaveStatus.NotFound) return NotFound();
            if(result.Status==ArticleSaveStatus.Saved) { TempData["WriterArticleStatus"]=id is null ? "Article saved as a draft." : "Article updated."; return RedirectToAction(nameof(Index)); }
            foreach(var error in result.Errors) ModelState.AddModelError("Form."+(error.Field=="Tags"?"TagsText":error.Field),localizer[error.MessageKey]);
            if(result.Status==ArticleSaveStatus.Conflict) ModelState.AddModelError("",localizer["The article changed. Reload it before trying again."]);
            Response.StatusCode=result.Status is ArticleSaveStatus.Conflict or ArticleSaveStatus.DuplicateSlug ? 409 : 400;
        }
        else Response.StatusCode=400;
        return View("Edit",new ArticleEditorViewModel(id,form,await articles.GetTypesAsync(ct)));
    }
    [HttpPost("{id:int}/submit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int id, CancellationToken ct)
    {
        if(await writers.GetOwnAsync(UserId,id,ct) is null) return NotFound();
        var result=await writers.SubmitAsync(UserId,id,ct);
        if(result==ArticleSaveStatus.Forbidden) return Forbid();
        TempData["WriterArticleStatus"]=result==ArticleSaveStatus.Saved ? "Article submitted for review." : "The article changed. Reload it before trying again.";
        return RedirectToAction(nameof(Details),new {id});
    }
}
