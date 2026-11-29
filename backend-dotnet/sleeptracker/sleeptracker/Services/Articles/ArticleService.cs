// Services/Articles/ArticleService.cs — articles publics avec EF Core. « Publié » = PublishedAt non nul et passé
// (heure UTC du TimeProvider). Lecture seule, sans suivi.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Articles;
using sleeptracker.Models;

namespace sleeptracker.Services;

public sealed class ArticleService(ApplicationDbContext db, TimeProvider time) : IArticleService
{
    private const int RelatedCount = 3;

    private IQueryable<Article> Published()
    {
        var now = time.GetUtcNow().UtcDateTime;
        return db.Articles.AsNoTracking().Where(a => a.Status == sleeptracker.Enums.ArticleStatus.Published && a.PublishedAt != null && a.PublishedAt <= now);
    }

    public async Task<ArticleListDto> GetListAsync(int? typeId, int? tagId, CancellationToken cancellationToken = default)
    {
        // Seuls les types et les tags d'au moins un article publié : aucun filtre qui ne mène à rien
        var types = await Published()
            .Select(a => a.Type)
            .Distinct()
            .OrderBy(t => t.Name)
            .Select(t => new ArticleFilterOptionDto(t.Id, t.Name))
            .ToListAsync(cancellationToken);
        var tags = await Published()
            .SelectMany(a => a.ArticleTags.Select(at => at.Tag))
            .Distinct()
            .OrderBy(t => t.Name)
            .Select(t => new ArticleFilterOptionDto(t.Id, t.Name))
            .ToListAsync(cancellationToken);

        // Un Id inconnu (lien modifié à la main) est ignoré plutôt que d'afficher une liste vide trompeuse
        typeId = types.Any(t => t.Id == typeId) ? typeId : null;
        tagId = tags.Any(t => t.Id == tagId) ? tagId : null;

        var query = Published();
        if (typeId is { } type)
            query = query.Where(a => a.TypeId == type);
        if (tagId is { } tag)
            query = query.Where(a => a.ArticleTags.Any(at => at.TagId == tag));

        return new ArticleListDto
        {
            Articles = await ToSummaries(query.OrderByDescending(a => a.PublishedAt).ThenBy(a => a.Title), cancellationToken),
            Types = types,
            Tags = tags,
            TypeId = typeId,
            TagId = tagId
        };
    }

    public async Task<ArticleDetailDto?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        var article = await Published()
            .Where(a => a.Slug == slug)
            .Select(a => new
            {
                a.Id, a.Slug, a.Title, a.Summary, a.Body, a.CoverImageUrl, PublishedAt = a.PublishedAt!.Value,
                Type = new ArticleFilterOptionDto(a.Type.Id, a.Type.Name),
                Tags = a.ArticleTags.OrderBy(at => at.Tag.Name).Select(at => new ArticleFilterOptionDto(at.Tag.Id, at.Tag.Name)).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (article is null)
            return null;

        var tagIds = article.Tags.Select(t => t.Id).ToList();
        var related = await ToSummaries(Published()
            .Where(a => a.Id != article.Id && (a.TypeId == article.Type.Id || a.ArticleTags.Any(at => tagIds.Contains(at.TagId))))
            .OrderByDescending(a => a.PublishedAt).ThenBy(a => a.Title)
            .Take(RelatedCount), cancellationToken);

        return new ArticleDetailDto(article.Slug, article.Title, article.Type, article.Summary, article.CoverImageUrl,
            article.PublishedAt, article.Tags, ArticleBodyParser.Parse(article.Body), related);
    }

    private static async Task<IReadOnlyList<ArticleSummaryDto>> ToSummaries(IQueryable<Article> query, CancellationToken cancellationToken) =>
        await query
            .Select(a => new ArticleSummaryDto(
                a.Slug, a.Title, new ArticleFilterOptionDto(a.Type.Id, a.Type.Name), a.Summary, a.CoverImageUrl, a.PublishedAt!.Value,
                a.ArticleTags.OrderBy(at => at.Tag.Name).Select(at => new ArticleFilterOptionDto(at.Tag.Id, at.Tag.Name)).ToList()))
            .ToListAsync(cancellationToken);
}
