// Services/Articles/IArticleService.cs — articles publics : seuls les articles publiés (PublishedAt passé) sont visibles.
using sleeptracker.DTOs.Articles;

namespace sleeptracker.Services;

public interface IArticleService
{
    /// <summary>Articles publiés, du plus récent au plus ancien, filtrés par type et par tag (null = tous).</summary>
    Task<ArticleListDto> GetListAsync(int? typeId, int? tagId, CancellationToken cancellationToken = default);

    /// <summary>Article publié par son slug, avec ses articles liés ; null s'il n'existe pas ou n'est pas encore publié.</summary>
    Task<ArticleDetailDto?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);
}
