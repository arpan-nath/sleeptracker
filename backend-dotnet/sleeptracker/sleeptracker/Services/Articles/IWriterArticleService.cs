using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Common;
namespace sleeptracker.Services;

public interface IWriterArticleService
{
    Task<IReadOnlyList<AdminArticleDto>> GetMineAsync(string userId, CancellationToken ct = default);
    Task<AdminArticleDto?> GetOwnAsync(string userId, int id, CancellationToken ct = default);
    Task<SaveResult<ArticleSaveStatus>> SaveWriterAsync(string userId, SaveArticleCommand command, CancellationToken ct = default);
    Task<ArticleSaveStatus> SubmitAsync(string userId, int id, CancellationToken ct = default);
    Task<SaveResult<ArticleSaveStatus>> ReviewAsync(string reviewerId, int id, bool accepted, string? reason, string? submissionToken, CancellationToken ct = default);
}
