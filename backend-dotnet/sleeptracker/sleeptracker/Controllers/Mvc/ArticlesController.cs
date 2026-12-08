// Controllers/Mvc/ArticlesController.cs — articles publics (cahier des charges 4.G) : liste filtrable (/Articles),
// détail par slug (/Articles/{slug}), j’aime et commentaires. Aucun calcul ni accès aux données ici : tout vient de IArticleService.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Articles;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Route("Articles")]
public class ArticlesController(IArticleService articles, IStringLocalizer<SharedResource> localizer) : Controller
{
    /// <summary>Filtres en GET (?type=1&amp;tag=3) : la liste filtrée a une adresse partageable.</summary>
    [HttpGet("")]
    [AllowAnonymous]
    public async Task<IActionResult> Index(int? type, int? tag, CancellationToken cancellationToken) =>
        View(await articles.GetListAsync(type, tag, cancellationToken, CurrentUserId()));

    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> Details(string slug, CancellationToken cancellationToken) =>
        await articles.GetBySlugAsync(slug, cancellationToken, CurrentUserId(), CanModerateComments()) is { } article
            ? View(article)
            : NotFound();

    [HttpPost("{slug}/like")]
    [Authorize(Policy = "UserSpace")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLike(string slug, string? returnUrl, CancellationToken cancellationToken)
    {
        if (CurrentUserId() is not { } userId) return Forbid();
        var status = await articles.ToggleLikeAsync(slug, userId, cancellationToken);
        if (status is null) return NotFound();
        if (WantsJson()) return Ok(status);
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(Details), new { slug });
    }

    [HttpPost("{slug}/comments")]
    [Authorize(Policy = "UserSpace")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(string slug, [FromForm] string? content, CancellationToken cancellationToken)
    {
        if (CurrentUserId() is not { } userId) return Forbid();
        var result = await articles.AddCommentAsync(slug, userId, content, cancellationToken);
        if (result.Status == ArticleCommentSaveStatus.NotFound) return NotFound();
        if (result.Status == ArticleCommentSaveStatus.Created)
        {
            TempData["ArticleCommentStatus"] = "Your comment has been posted.";
            return Redirect(Url.Action(nameof(Details), new { slug }) + "#comments");
        }

        foreach (var error in result.ValidationErrors)
            ModelState.AddModelError(error.Field, localizer[error.MessageKey]);
        Response.StatusCode = StatusCodes.Status400BadRequest;
        ViewData["CommentDraft"] = content ?? string.Empty;
        var article = await articles.GetBySlugAsync(slug, cancellationToken, userId, CanModerateComments());
        return article is null ? NotFound() : View("Details", article);
    }

    [HttpPost("{slug}/comments/{commentId:int}/delete")]
    [Authorize(Policy = "UserSpace")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(string slug, int commentId, CancellationToken cancellationToken)
    {
        if (CurrentUserId() is not { } userId) return Forbid();
        var status = await articles.DeleteCommentAsync(slug, commentId, userId, CanModerateComments(), cancellationToken);
        if (status == ArticleCommentDeleteStatus.NotFound) return NotFound();
        if (status == ArticleCommentDeleteStatus.Forbidden) return Forbid();
        TempData["ArticleCommentStatus"] = "Your comment has been deleted.";
        return Redirect(Url.Action(nameof(Details), new { slug }) + "#comments");
    }

    private string? CurrentUserId() =>
        User.Identity?.IsAuthenticated == true
            ? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")
            : null;

    private bool CanModerateComments() =>
        User.Identity?.IsAuthenticated == true && AdminArticleAccess.Roles.Any(User.IsInRole);

    private bool WantsJson() =>
        Request.Headers.Accept.Any(h => h?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);
}
