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
public sealed class AdminArticlesController(IAdminArticleService articles, TimeProvider time,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(new AdminArticleListViewModel(await articles.GetListAsync(ct), time.GetUtcNow().UtcDateTime));

    [HttpGet("new")]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        View("Edit", await EditorAsync(null, new(), ct));

    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var article = await articles.GetAsync(id, ct);
        if (article is null) return NotFound();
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
        if (!await articles.SetPublishedAsync(id, publish, ct)) return NotFound();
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
        if (!await articles.DeleteAsync(id, ct)) return NotFound();
        TempData["AdminArticleStatus"] = "Article deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<ArticleEditorViewModel> EditorAsync(int? id, ArticleInputModel form, CancellationToken ct) =>
        new(id, form, await articles.GetTypesAsync(ct));
}
