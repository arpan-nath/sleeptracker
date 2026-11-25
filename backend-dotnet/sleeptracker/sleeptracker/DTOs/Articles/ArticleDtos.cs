// DTOs/Articles/ArticleDtos.cs — articles publics (/Articles), déjà filtrés et mis en forme par IArticleService.
namespace sleeptracker.DTOs.Articles;

/// <summary>Type ou tag proposé dans les filtres.</summary>
public sealed record ArticleFilterOptionDto(int Id, string Name);

public sealed record ArticleSummaryDto(
    string Slug,
    string Title,
    ArticleFilterOptionDto Type,
    string Summary,
    string? CoverImageUrl,
    DateTime PublishedAt,
    IReadOnlyList<ArticleFilterOptionDto> Tags);

public sealed record ArticleListDto
{
    public IReadOnlyList<ArticleSummaryDto> Articles { get; init; } = [];
    public IReadOnlyList<ArticleFilterOptionDto> Types { get; init; } = [];
    public IReadOnlyList<ArticleFilterOptionDto> Tags { get; init; } = [];
    /// <summary>Filtres appliqués ; null = tous. Un Id inconnu est ignoré (null).</summary>
    public int? TypeId { get; init; }
    public int? TagId { get; init; }
}

/// <summary>Bloc du corps d'un article : texte brut, encodé par la vue (aucun HTML venu de la base n'est interprété).</summary>
public sealed record ArticleBlockDto(ArticleBlockKind Kind, string Text, IReadOnlyList<string> Items);

public enum ArticleBlockKind
{
    Paragraph,
    /// <summary>Ligne « ## Titre » du corps.</summary>
    Heading,
    /// <summary>Lignes consécutives « - élément ».</summary>
    List
}

public sealed record ArticleDetailDto(
    string Slug,
    string Title,
    ArticleFilterOptionDto Type,
    string Summary,
    string? CoverImageUrl,
    DateTime PublishedAt,
    IReadOnlyList<ArticleFilterOptionDto> Tags,
    IReadOnlyList<ArticleBlockDto> Body,
    IReadOnlyList<ArticleSummaryDto> Related);
