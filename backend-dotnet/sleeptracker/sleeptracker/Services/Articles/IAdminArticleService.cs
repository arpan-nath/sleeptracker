using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Common;

namespace sleeptracker.Services;

// À appeler depuis un contrôleur protégé pour l'administration des articles, jamais depuis l'API publique.
public interface IAdminArticleService
{
    Task<AdminCatalogPage<AdminArticleDto>> GetPageAsync(int page, CancellationToken ct = default, string? search = null, string? state = null, int? typeId = null);
    Task<IReadOnlyList<AdminArticleDto>> GetListAsync(CancellationToken cancellationToken = default, string? search = null, string? state = null, int? typeId = null);
    Task<AdminArticleDto?> GetAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ArticleFilterOptionDto>> GetTypesAsync(CancellationToken cancellationToken = default);
    Task<SaveResult<ArticleSaveStatus>> SaveAsync(string authorUserId, SaveArticleCommand command, CancellationToken cancellationToken = default);
    Task<bool> SetPublishedAsync(int id, bool published, CancellationToken cancellationToken = default, string? actorId = null);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default, string? actorId = null);
    Task<AdminArticleCommentsDto?> GetCommentsAsync(int articleId, CancellationToken cancellationToken = default);
    Task<bool> DeleteCommentAsync(int articleId, int commentId, CancellationToken cancellationToken = default, string? actorId = null);
}
