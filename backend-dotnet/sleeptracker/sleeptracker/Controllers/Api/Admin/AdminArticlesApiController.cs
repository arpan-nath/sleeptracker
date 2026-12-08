using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Common;
using sleeptracker.Enums;
using sleeptracker.Services;
using sleeptracker.Services.Identity;
using ArticleInput = sleeptracker.Controllers.Api.WriterArticlesApiController.ArticleInput;

namespace sleeptracker.Controllers.Api.Admin;

// Même périmètre que le contrôleur Razor ; chaque mutation réutilise le service et son journal d'audit.
[Authorize(Policy = ApiAuth.AdminArticlesPolicy)]
[Route("api/admin/articles")]
public sealed class AdminArticlesApiController(IAdminArticleService articles, IWriterArticleService workflow,
    TimeProvider time, IStringLocalizer<SharedResource> localizer) : AdminApiControllerBase(localizer)
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct, string? search = null, string? state = null, int? typeId = null, int page = 1)
    {
        search = (search ?? "").Trim();
        if (search.Length > 200 || (!string.IsNullOrEmpty(state) && state != "Scheduled" && !Enum.GetNames<ArticleStatus>().Contains(state)))
            return BadRequest();
        var result = await articles.GetPageAsync(page, ct, search, state, typeId);
        return Ok(new { result.Items, result.Page, result.PageCount, result.Total, UtcNow = time.GetUtcNow(), Types = await TypesAsync(ct) });
    }

    [HttpGet("types")]
    public async Task<IActionResult> Types(CancellationToken ct) => Ok(await TypesAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var article = await articles.GetAsync(id, ct);
        return article is null ? NotFoundProblem("This article does not exist.") : Ok(new {
            Article = article, CanReview = article.RequiresReview && article.Status == ArticleStatus.Submitted && article.AuthorUserId != UserId
        });
    }

    [HttpPost]
    public Task<IActionResult> Create(ArticleInput input, CancellationToken ct) => Save(null, input, ct);
    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, ArticleInput input, CancellationToken ct) => Save(id, input, ct);

    private async Task<IActionResult> Save(int? id, ArticleInput input, CancellationToken ct)
    {
        var errors = new List<FieldError>();
        if (string.IsNullOrWhiteSpace(input.Title)) errors.Add(new("Title", "required", "Enter an article title."));
        if (input.TypeId is null) errors.Add(new("TypeId", "required", "Choose an article type."));
        if (string.IsNullOrWhiteSpace(input.Summary)) errors.Add(new("Summary", "required", "Write a short summary of the article."));
        if (string.IsNullOrWhiteSpace(input.Body)) errors.Add(new("Body", "required", "Write the article content."));
        if (errors.Count > 0) return UnprocessableProblem("The article was not saved. Check the fields below.", errors);
        var tags = (input.TagsText ?? "").Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return Result(await articles.SaveAsync(UserId, new(id, input.Title!, input.Slug, input.TypeId!.Value, input.Summary!, input.Body!, input.CoverImageUrl, tags), ct));
    }

    [HttpPost("{id:int}/publish")]
    public async Task<IActionResult> Publish(int id, CancellationToken ct) =>
        await articles.SetPublishedAsync(id, true, ct, UserId) ? NoContent() : NotFoundProblem("This article does not exist.");
    [HttpPost("{id:int}/unpublish")]
    public async Task<IActionResult> Unpublish(int id, CancellationToken ct) =>
        await articles.SetPublishedAsync(id, false, ct, UserId) ? NoContent() : NotFoundProblem("This article does not exist.");
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await articles.DeleteAsync(id, ct, UserId) ? NoContent() : NotFoundProblem("This article does not exist.");

    [HttpGet("{id:int}/comments")]
    public async Task<IActionResult> Comments(int id, CancellationToken ct) =>
        await articles.GetCommentsAsync(id, ct) is { } result ? Ok(result) : NotFoundProblem("This article does not exist.");

    [HttpDelete("{id:int}/comments/{commentId:int}")]
    public async Task<IActionResult> DeleteComment(int id, int commentId, CancellationToken ct) =>
        await articles.DeleteCommentAsync(id, commentId, ct, UserId) ? NoContent() : NotFoundProblem("This comment does not exist.");

    public sealed record ReviewInput(bool? Accepted, string? Reason, string? SubmissionToken);
    [HttpPost("{id:int}/review")]
    public async Task<IActionResult> Review(int id, ReviewInput input, CancellationToken ct)
    {
        if (input.Accepted is null) return UnprocessableProblem("Choose whether to publish or reject the article.", []);
        return Result(await workflow.ReviewAsync(UserId, id, input.Accepted.Value, input.Reason, input.SubmissionToken, ct));
    }

    private IActionResult Result(SaveResult<ArticleSaveStatus> result) => result.Status switch {
        ArticleSaveStatus.Saved => NoContent(),
        ArticleSaveStatus.Forbidden => ForbiddenProblem(),
        ArticleSaveStatus.NotFound => NotFoundProblem("This article does not exist."),
        ArticleSaveStatus.Conflict when result.Errors.Count == 0 => ConflictProblem("The article changed or you cannot review your own article."),
        _ => ValidationResult(result)
    };

    private ObjectResult ValidationResult(SaveResult<ArticleSaveStatus> result)
    {
        var response = UnprocessableProblem("The article was not saved. Check the fields below.",
            result.Errors.Select(e => e.Field == "Tags" ? e with { Field = "TagsText" } : e).ToArray());
        if (result.Status is ArticleSaveStatus.DuplicateSlug or ArticleSaveStatus.Conflict)
        {
            response.StatusCode = 409;
            ((ProblemDetails)response.Value!).Status = 409;
        }
        return response;
    }

    private async Task<IReadOnlyList<ArticleFilterOptionDto>> TypesAsync(CancellationToken ct) =>
        (await articles.GetTypesAsync(ct)).Select(t => t with { Name = Localizer[t.Name] }).ToArray();
}
