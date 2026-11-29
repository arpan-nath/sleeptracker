namespace sleeptracker.DTOs.Articles;

public sealed record SaveArticleCommand(int? Id, string Title, string? Slug, int TypeId,
    string Summary, string Body, string? CoverImageUrl, IReadOnlyList<string> Tags);

public enum ArticleSaveStatus { Saved, NotFound, InvalidInput, DuplicateSlug, Conflict, Forbidden }

public sealed record AdminArticleDto(int Id, string Title, string Slug, int TypeId, string Summary,
    string Body, string? CoverImageUrl, DateTime? PublishedAt, IReadOnlyList<string> Tags, sleeptracker.Enums.ArticleStatus Status, bool RequiresReview, string? RejectionReason, string AuthorUserId, string? SubmissionToken);
