// Services/Articles/IArticleService.cs — articles publics : seuls les articles publiés (PublishedAt passé) sont visibles.
using sleeptracker.DTOs.Articles;

namespace sleeptracker.Services;

public interface IArticleService
{
    /// <summary>Articles publiés, du plus récent au plus ancien, filtrés par type et par tag (null = tous).</summary>
    Task<ArticleListDto> GetListAsync(int? typeId, int? tagId, CancellationToken cancellationToken = default, string? currentUserId = null);

    /// <summary>Article publié par son slug, avec ses articles liés, ses j’aime et ses commentaires ; null s'il n'existe pas ou n'est pas encore publié.</summary>
    Task<ArticleDetailDto?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default, string? currentUserId = null, bool canModerateComments = false);

    /// <summary>Ajoute ou retire le j’aime de l’utilisateur sur un article publié ; null si l’article n’existe pas ou n’est pas publié.</summary>
    Task<ArticleLikeStatusDto?> ToggleLikeAsync(string slug, string userId, CancellationToken cancellationToken = default);

    /// <summary>Publie un commentaire sur un article publié, après validation serveur.</summary>
    Task<ArticleCommentSaveResult> AddCommentAsync(string slug, string userId, string? content, CancellationToken cancellationToken = default);

    /// <summary>Supprime un commentaire (auteur du commentaire ou modérateur autorisé).</summary>
    Task<ArticleCommentDeleteStatus> DeleteCommentAsync(string slug, int commentId, string userId, bool canModerate = false, CancellationToken cancellationToken = default);
}
