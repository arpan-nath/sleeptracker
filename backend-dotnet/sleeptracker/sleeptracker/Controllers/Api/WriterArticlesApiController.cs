// Controllers/Api/WriterArticlesApiController.cs — « Mes articles » du rédacteur pour le client React (issue #86) :
// liste, détail (avec le motif d'un refus), création et modification d'un brouillon, soumission à la relecture.
// Mêmes règles que WriterArticlesController (Razor) : rôle Redacteur actif, articles de l'auteur seulement, édition des
// brouillons et des refus seulement ; la validation et les transitions restent dans IWriterArticleService.
// Le rôle est vérifié en base (le jeton d'accès ne porte pas les rôles), comme /api/account/access.
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Common;
using sleeptracker.Enums;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api;

[Route("api/writer/articles")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WriterArticlesApiController(
    IWriterArticleService writers,
    IAdminArticleService articles,
    IAccountAccessService access,
    IStringLocalizer<SharedResource> localizer) : ApiControllerBase(localizer)
{
    public sealed record WriterArticleDto(int Id, string Title, string Slug, int TypeId, string TypeName, string Summary,
        string Body, string? CoverImageUrl, IReadOnlyList<string> Tags, ArticleStatus Status, string? RejectionReason, bool Editable);

    /// <summary>Saisie du formulaire, comme ArticleInputModel ; tags séparés par des virgules ou des retours à la ligne.</summary>
    public sealed record ArticleInput(string? Title, string? Slug, int? TypeId, string? Summary, string? Body,
        string? CoverImageUrl, string? TagsText);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WriterArticleDto>>> GetMine(CancellationToken ct)
    {
        if (!await IsWriterAsync(ct)) return Forbid();
        var types = await TypesAsync(ct);
        return Ok((await writers.GetMineAsync(UserId, ct)).Select(a => Map(a, types)).ToList());
    }

    /// <summary>Types d'articles proposés dans le formulaire, déjà traduits.</summary>
    [HttpGet("types")]
    public async Task<ActionResult<IReadOnlyList<ArticleFilterOptionDto>>> GetTypes(CancellationToken ct)
    {
        if (!await IsWriterAsync(ct)) return Forbid();
        return Ok((await TypesAsync(ct)).Values.ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WriterArticleDto>> Get(int id, CancellationToken ct)
    {
        if (!await IsWriterAsync(ct)) return Forbid();
        return await writers.GetOwnAsync(UserId, id, ct) is { } article
            ? Ok(Map(article, await TypesAsync(ct)))
            : NotFoundProblem("This article does not exist.");
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Create(ArticleInput input, CancellationToken ct) => SaveAsync(null, input, ct);

    [HttpPut("{id:int}")]
    public Task<IActionResult> Update(int id, ArticleInput input, CancellationToken ct) => SaveAsync(id, input, ct);

    [HttpPost("{id:int}/submit")]
    public async Task<IActionResult> Submit(int id, CancellationToken ct)
    {
        if (!await IsWriterAsync(ct)) return Forbid();
        if (await writers.GetOwnAsync(UserId, id, ct) is null) return NotFoundProblem("This article does not exist.");
        return await writers.SubmitAsync(UserId, id, ct) switch
        {
            ArticleSaveStatus.Saved => Ok(Map((await writers.GetOwnAsync(UserId, id, ct))!, await TypesAsync(ct))),
            ArticleSaveStatus.Forbidden => Forbid(),
            _ => ConflictProblem("The article changed. Reload it before trying again."),
        };
    }

    private async Task<IActionResult> SaveAsync(int? id, ArticleInput input, CancellationToken ct)
    {
        if (!await IsWriterAsync(ct)) return Forbid();
        if (id is not null && await writers.GetOwnAsync(UserId, id.Value, ct) is null) return NotFoundProblem("This article does not exist.");

        // Champs obligatoires du formulaire Razor (ArticleInputModel), avec les mêmes messages
        var required = new List<FieldError>();
        if (string.IsNullOrWhiteSpace(input.Title)) required.Add(new("Title", "required", "Enter an article title."));
        if (input.TypeId is null) required.Add(new("TypeId", "required", "Choose an article type."));
        if (string.IsNullOrWhiteSpace(input.Summary)) required.Add(new("Summary", "required", "Write a short summary of the article."));
        if (string.IsNullOrWhiteSpace(input.Body)) required.Add(new("Body", "required", "Write the article content."));
        if (required.Count > 0) return UnprocessableProblem("The article was not saved. Check the fields below.", required);

        var tags = (input.TagsText ?? "").Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = await writers.SaveWriterAsync(UserId, new SaveArticleCommand(id, input.Title!, input.Slug, input.TypeId!.Value,
            input.Summary!, input.Body!, input.CoverImageUrl, tags), ct);
        switch (result.Status)
        {
            case ArticleSaveStatus.Saved:
                // Comme Razor, retour à « Mes articles » avec « Article enregistré comme brouillon » ou « Article mis à jour »
                return NoContent();
            case ArticleSaveStatus.Forbidden:
                return Forbid();
            case ArticleSaveStatus.NotFound:
                return NotFoundProblem("This article does not exist.");
            case ArticleSaveStatus.Conflict when result.Errors.Count == 0:
                return ConflictProblem("The article changed. Reload it before trying again.");
            default:
                // Erreurs du service (longueurs, slug, HTML, type, tags) ; « Tags » correspond au champ TagsText du formulaire
                return UnprocessableProblem("The article was not saved. Check the fields below.",
                    result.Errors.Select(e => e.Field == "Tags" ? e with { Field = "TagsText" } : e).ToList());
        }
    }

    private async Task<bool> IsWriterAsync(CancellationToken ct) => (await access.GetAsync(UserId, ct)).IsWriter;

    private async Task<Dictionary<int, ArticleFilterOptionDto>> TypesAsync(CancellationToken ct) =>
        (await articles.GetTypesAsync(ct)).ToDictionary(t => t.Id, t => t with { Name = Localizer[t.Name] });

    private static WriterArticleDto Map(AdminArticleDto a, Dictionary<int, ArticleFilterOptionDto> types) =>
        new(a.Id, a.Title, a.Slug, a.TypeId, types.TryGetValue(a.TypeId, out var type) ? type.Name : "", a.Summary, a.Body,
            a.CoverImageUrl, a.Tags, a.Status, a.RejectionReason, a.Status is ArticleStatus.Draft or ArticleStatus.Rejected);
}
