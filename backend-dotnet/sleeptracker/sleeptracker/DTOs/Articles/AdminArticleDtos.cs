namespace sleeptracker.DTOs.Articles;

public sealed record SaveArticleCommand(int? Id, string Title, string? Slug, int TypeId,
    string Summary, string Body, string? CoverImageUrl, IReadOnlyList<string> Tags);

public enum ArticleSaveStatus { Saved, NotFound, InvalidInput, DuplicateSlug, Conflict }

public sealed record AdminArticleDto(int Id, string Title, string Slug, int TypeId, string Summary,
    string Body, string? CoverImageUrl, DateTime? PublishedAt, IReadOnlyList<string> Tags);
