// Controllers/Api/ArticlesApiController.cs — articles publiés pour le client React (/api/articles, issue #86),
// mêmes données que /Articles (IArticleService) : liste filtrable par type et tag, détail par slug.
// Seule différence avec la vue : le nom du type (donnée de référence « Conseil », « Témoignage », « Science ») arrive déjà
// traduit dans la langue de la requête, comme Localizer[type.Name] dans Views/Articles.
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Articles;
using sleeptracker.Services;

namespace sleeptracker.Controllers.Api;

[AllowAnonymous]
[Route("api/articles")]
public sealed class ArticlesApiController(IArticleService articles, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    /// <summary>Articles publiés, filtrés par type et par tag (un Id inconnu est ignoré : <c>typeId</c> / <c>tagId</c> null).</summary>
    [HttpGet]
    [ProducesResponseType<ArticleListDto>(StatusCodes.Status200OK)]
    public async Task<ArticleListDto> GetList([FromQuery] int? type, [FromQuery] int? tag, CancellationToken cancellationToken = default)
    {
        var list = await articles.GetListAsync(type, tag, cancellationToken);
        return list with
        {
            Articles = list.Articles.Select(Localized).ToList(),
            Types = list.Types.Select(Localized).ToList(),
        };
    }

    /// <summary>Un article publié, avec son corps en blocs de texte brut et ses articles liés ; 404 s'il n'est pas publié.</summary>
    [HttpGet("{slug}")]
    [ProducesResponseType<ArticleDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(string slug, CancellationToken cancellationToken = default)
    {
        if (await articles.GetBySlugAsync(slug, cancellationToken) is not { } article)
            return NotFoundProblem("This article does not exist.");
        return Ok(article with { Type = Localized(article.Type), Related = article.Related.Select(Localized).ToList() });
    }

    private ArticleFilterOptionDto Localized(ArticleFilterOptionDto type) => type with { Name = Localizer[type.Name] };

    private ArticleSummaryDto Localized(ArticleSummaryDto article) => article with { Type = Localized(article.Type) };
}
