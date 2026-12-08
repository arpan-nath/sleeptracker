using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Articles;
using sleeptracker.Models.ViewModels.AdminArticles;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize(Policy = AdminArticleAccess.Policy)]
[Route("Admin/Articles")]
[sleeptracker.Filters.AdminListContext("search", "state", "typeId", "page")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminArticlesController(IAdminArticleService articles, IWriterArticleService workflow, TimeProvider time,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct, string? search = null, string? state = null, int? typeId = null, int page = 1)
    {
        search = (search ?? "").Trim();
        if (!ModelState.IsValid || search.Length > 200 || (state is not null && state != "" && state != "Scheduled"
            && !Enum.GetNames<sleeptracker.Enums.ArticleStatus>().Contains(state))) return BadRequest();
        var result = await articles.GetPageAsync(page, ct, search, state, typeId);
        return View(new AdminArticleListViewModel(result.Items,
            time.GetUtcNow().UtcDateTime, search, state, typeId, await articles.GetTypesAsync(ct), result.Page, result.PageCount, result.Total));
    }

    [HttpGet("new")]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        View("Edit", await EditorAsync(null, new(), ct));

    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var article = await articles.GetAsync(id, ct);
        if (article is null) return NotFound();
        if (article.RequiresReview) return RedirectToAction(nameof(Review), new { id });
        return View(await EditorAsync(id, new ArticleInputModel
        {
            Title = article.Title, Slug = article.Slug, TypeId = article.TypeId, Summary = article.Summary,
            Body = article.Body, CoverImageUrl = article.CoverImageUrl, TagsText = string.Join(", ", article.Tags)
        }, ct));
    }

    [HttpPost("new")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind(Prefix = "Form")] ArticleInputModel form, CancellationToken ct) => SaveAsync(null, form, ct);

    [HttpPost("{id:int}/edit")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] ArticleInputModel form, CancellationToken ct) => SaveAsync(id, form, ct);

    private async Task<IActionResult> SaveAsync(int? id, ArticleInputModel form, CancellationToken ct)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is not { Length: > 0 } userId) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await articles.SaveAsync(userId, form.ToCommand(id), ct);
            if (result.Status == ArticleSaveStatus.Forbidden) return Forbid();
            if (result.Status == ArticleSaveStatus.NotFound) return NotFound();
            if (result.Status == ArticleSaveStatus.Saved)
            {
                TempData["AdminArticleStatus"] = id is null ? "Article saved as a draft." : "Article updated.";
                return RedirectToAction(nameof(Index));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError("Form." + (error.Field == "Tags" ? "TagsText" : error.Field), localizer[error.MessageKey]);
            Response.StatusCode = result.Status is ArticleSaveStatus.DuplicateSlug or ArticleSaveStatus.Conflict ? 409 : 400;
        }
        else Response.StatusCode = 400;
        return View("Edit", await EditorAsync(id, form, ct));
    }

    [HttpPost("{id:int}/publish")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Publish(int id, CancellationToken ct) => PublicationAsync(id, true, ct);

    [HttpPost("{id:int}/unpublish")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Unpublish(int id, CancellationToken ct) => PublicationAsync(id, false, ct);

    private async Task<IActionResult> PublicationAsync(int id, bool publish, CancellationToken ct)
    {
        if (!await articles.SetPublishedAsync(id, publish, ct, User.FindFirstValue(ClaimTypes.NameIdentifier))) return NotFound();
        TempData["AdminArticleStatus"] = publish ? "Article published." : "Article unpublished.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}/delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var article = await articles.GetAsync(id, ct);
        return article is null ? NotFound() : View(article);
    }

    [HttpPost("{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        if (!await articles.DeleteAsync(id, ct, User.FindFirstValue(ClaimTypes.NameIdentifier))) return NotFound();
        TempData["AdminArticleStatus"] = "Article deleted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}/comments")]
    public async Task<IActionResult> Comments(int id, CancellationToken ct)
    {
        var model = await articles.GetCommentsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost("{id:int}/comments/{commentId:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(int id, int commentId, CancellationToken ct)
    {
        if (!await articles.DeleteCommentAsync(id, commentId, ct, User.FindFirstValue(ClaimTypes.NameIdentifier)))
            return NotFound();
        TempData["AdminArticleCommentStatus"] = "Comment deleted.";
        return RedirectToAction(nameof(Comments), new { id });
    }

    [HttpGet("{id:int}/review")]
    public async Task<IActionResult> Review(int id, CancellationToken ct)
    {
        var article=await articles.GetAsync(id,ct);
        return article is null || !article.RequiresReview ? NotFound() : View(article);
    }

    [HttpPost("{id:int}/review"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, bool? accepted, string? reason, string? submissionToken, CancellationToken ct)
    {
        if(User.FindFirstValue(ClaimTypes.NameIdentifier) is not {Length:>0} userId) return Forbid();
        var article=await articles.GetAsync(id,ct);
        if(article is null || !article.RequiresReview) return NotFound();
        if(accepted is null) ModelState.AddModelError("",localizer["Choose whether to publish or reject the article."]);
        if(ModelState.IsValid)
        {
            var result=await workflow.ReviewAsync(userId,id,accepted!.Value,reason,submissionToken,ct);
            if(result.Status==ArticleSaveStatus.Forbidden) return Forbid();
            if(result.Status==ArticleSaveStatus.Saved)
            {
                TempData["AdminArticleStatus"]=accepted.Value ? "Article published." : "Article rejected.";
                return RedirectToAction(nameof(Index));
            }
            foreach(var error in result.Errors) ModelState.AddModelError(error.Field,localizer[error.MessageKey]);
            if(result.Status==ArticleSaveStatus.Conflict) ModelState.AddModelError("",localizer["The article changed or you cannot review your own article."]);
            Response.StatusCode=result.Status==ArticleSaveStatus.Conflict?409:400;
        }
        else Response.StatusCode=400;
        ViewData["Reason"]=reason;
        return View(await articles.GetAsync(id,ct));
    }

    private async Task<ArticleEditorViewModel> EditorAsync(int? id, ArticleInputModel form, CancellationToken ct) =>
        new(id, form, await articles.GetTypesAsync(ct));
}
