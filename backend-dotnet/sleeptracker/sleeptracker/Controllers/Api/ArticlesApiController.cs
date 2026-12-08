// Controllers/Api/ArticlesApiController.cs — articles publiés pour le client React (/api/articles, issue #86),
// mêmes données que /Articles (IArticleService) : liste filtrable par type et tag, détail par slug, j’aime et commentaires.
// Seule différence avec la vue : le nom du type (donnée de référence « Conseil », « Témoignage », « Science ») arrive déjà
// traduit dans la langue de la requête, comme Localizer[type.Name] dans Views/Articles.
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Articles;
using sleeptracker.Services;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api;

[Route("api/articles")]
public sealed class ArticlesApiController(IArticleService articles, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    public sealed record AddArticleCommentRequest(string? Content);

    /// <summary>Articles publiés, filtrés par type et par tag (un Id inconnu est ignoré : <c>typeId</c> / <c>tagId</c> null).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<ArticleListDto>(StatusCodes.Status200OK)]
    public async Task<ArticleListDto> GetList([FromQuery] int? type, [FromQuery] int? tag, CancellationToken cancellationToken = default)
    {
        var userId = await OptionalUserIdAsync();
        Response.Headers.CacheControl = "no-store";
        var list = await articles.GetListAsync(type, tag, cancellationToken, userId);
        return list with
        {
            Articles = list.Articles.Select(Localized).ToList(),
            Types = list.Types.Select(Localized).ToList(),
        };
    }

    /// <summary>Un article publié, avec son corps en blocs de texte brut, ses j’aime, ses commentaires et ses articles liés ; 404 s'il n'est pas publié.</summary>
    [HttpGet("{slug}")]
    [AllowAnonymous]
    [ProducesResponseType<ArticleDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(string slug, CancellationToken cancellationToken = default)
    {
        var userId = await OptionalUserIdAsync();
        Response.Headers.CacheControl = "no-store";
        if (await articles.GetBySlugAsync(slug, cancellationToken, userId) is not { } article)
            return NotFoundProblem("This article does not exist.");
        return Ok(article with { Type = Localized(article.Type), Related = article.Related.Select(Localized).ToList() });
    }

    /// <summary>Ajoute ou retire le j’aime de l’utilisateur connecté sur un article publié.</summary>
    [HttpPost("{slug}/like")]
    [ProducesResponseType<ArticleLikeStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ToggleLike(string slug, CancellationToken cancellationToken = default)
    {
        if (await articles.ToggleLikeAsync(slug, UserId, cancellationToken) is not { } result)
            return NotFoundProblem("This article does not exist.");
        return Ok(result);
    }

    /// <summary>Ajoute un commentaire sur un article publié.</summary>
    [HttpPost("{slug}/comments")]
    [ProducesResponseType<ArticleCommentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AddComment(string slug, [FromBody] AddArticleCommentRequest request, CancellationToken cancellationToken = default)
    {
        var result = await articles.AddCommentAsync(slug, UserId, request.Content, cancellationToken);
        return result.Status switch
        {
            ArticleCommentSaveStatus.Created => StatusCode(StatusCodes.Status201Created, result.Comment),
            ArticleCommentSaveStatus.NotFound => NotFoundProblem("This article does not exist."),
            _ => UnprocessableProblem("Check your comment before posting.", result.ValidationErrors)
        };
    }

    /// <summary>Supprime un commentaire appartenant à l’utilisateur connecté.</summary>
    [HttpDelete("{slug}/comments/{commentId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteComment(string slug, int commentId, CancellationToken cancellationToken = default)
    {
        var status = await articles.DeleteCommentAsync(slug, commentId, UserId, canModerate: false, cancellationToken);
        return status switch
        {
            ArticleCommentDeleteStatus.Deleted => NoContent(),
            ArticleCommentDeleteStatus.Forbidden => Forbid(),
            _ => NotFoundProblem("This comment does not exist.")
        };
    }

    private async Task<string?> OptionalUserIdAsync()
    {
        var auth = await HttpContext.AuthenticateAsync(ApiAuth.Scheme);
        if (!auth.Succeeded || auth.Principal?.HasClaim("scope", ApiAuth.ApiScope) != true)
            return null;
        return auth.Principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? auth.Principal.FindFirstValue("sub");
    }

    private ArticleFilterOptionDto Localized(ArticleFilterOptionDto type) => type with { Name = Localizer[type.Name] };

    private ArticleSummaryDto Localized(ArticleSummaryDto article) => article with { Type = Localized(article.Type) };
}
