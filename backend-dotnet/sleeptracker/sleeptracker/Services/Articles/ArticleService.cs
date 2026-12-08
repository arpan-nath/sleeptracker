// Services/Articles/ArticleService.cs — articles publics avec EF Core : lecture, j’aime et commentaires.
// « Publié » = Status Published et PublishedAt non nul et passé (heure UTC du TimeProvider).
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Common;
using sleeptracker.Models;

namespace sleeptracker.Services;

public sealed class ArticleService(ApplicationDbContext db, TimeProvider time) : IArticleService
{
    private const int RelatedCount = 3;
    public const int MaxCommentLength = 2000;

    private IQueryable<Article> Published()
    {
        var now = time.GetUtcNow().UtcDateTime;
        return db.Articles.AsNoTracking().Where(a => a.Status == sleeptracker.Enums.ArticleStatus.Published && a.PublishedAt != null && a.PublishedAt <= now);
    }

    public async Task<ArticleListDto> GetListAsync(int? typeId, int? tagId, CancellationToken cancellationToken = default, string? currentUserId = null)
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
            Articles = await ToSummaries(query.OrderByDescending(a => a.PublishedAt).ThenBy(a => a.Title), currentUserId, cancellationToken),
            Types = types,
            Tags = tags,
            TypeId = typeId,
            TagId = tagId
        };
    }

    public async Task<ArticleDetailDto?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default,
        string? currentUserId = null, bool canModerateComments = false)
    {
        var article = await Published()
            .Where(a => a.Slug == slug)
            .Select(a => new
            {
                a.Id, a.Slug, a.Title, a.Summary, a.Body, a.CoverImageUrl, PublishedAt = a.PublishedAt!.Value,
                Type = new ArticleFilterOptionDto(a.Type.Id, a.Type.Name),
                Tags = a.ArticleTags.OrderBy(at => at.Tag.Name).Select(at => new ArticleFilterOptionDto(at.Tag.Id, at.Tag.Name)).ToList(),
                LikeCount = a.Likes.Count(),
                LikedByCurrentUser = currentUserId != null && a.Likes.Any(l => l.UserId == currentUserId)
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (article is null)
            return null;

        var tagIds = article.Tags.Select(t => t.Id).ToList();
        var related = await ToSummaries(Published()
            .Where(a => a.Id != article.Id && (a.TypeId == article.Type.Id || a.ArticleTags.Any(at => tagIds.Contains(at.TagId))))
            .OrderByDescending(a => a.PublishedAt).ThenBy(a => a.Title)
            .Take(RelatedCount), currentUserId, cancellationToken);

        var rawComments = await db.ArticleComments.AsNoTracking()
            .Where(c => c.ArticleId == article.Id)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new
            {
                c.Id, c.UserId, c.User.UserName, c.User.Email, c.Content, c.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var comments = rawComments
            .Select(c => new ArticleCommentDto(
                c.Id,
                FormatAuthorName(c.UserName, c.Email),
                c.Content,
                c.CreatedAt,
                currentUserId is not null && (c.UserId == currentUserId || canModerateComments)))
            .ToList();

        return new ArticleDetailDto(
            article.Slug, article.Title, article.Type, article.Summary, article.CoverImageUrl,
            article.PublishedAt, article.Tags, ArticleBodyParser.Parse(article.Body), related,
            article.LikeCount, article.LikedByCurrentUser, comments);
    }

    public async Task<ArticleLikeStatusDto?> ToggleLikeAsync(string slug, string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var articleId = await Published()
            .Where(a => a.Slug == slug)
            .Select(a => (int?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (articleId is not { } id)
            return null;

        var existing = await db.ArticleLikes
            .SingleOrDefaultAsync(l => l.ArticleId == id && l.UserId == userId, cancellationToken);

        bool liked;
        if (existing is not null)
        {
            db.ArticleLikes.Remove(existing);
            await db.SaveChangesAsync(cancellationToken);
            liked = false;
        }
        else
        {
            db.ArticleLikes.Add(new ArticleLike
            {
                ArticleId = id,
                UserId = userId,
                CreatedAt = time.GetUtcNow().UtcDateTime
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                liked = true;
            }
            catch (DbUpdateException)
            {
                // Double-clic concurrent : l'index unique (UserId, ArticleId) a déjà enregistré le j'aime
                db.ChangeTracker.Clear();
                liked = await db.ArticleLikes.AsNoTracking()
                    .AnyAsync(l => l.ArticleId == id && l.UserId == userId, cancellationToken);
            }
        }

        var count = await db.ArticleLikes.AsNoTracking()
            .CountAsync(l => l.ArticleId == id, cancellationToken);
        return new ArticleLikeStatusDto(liked, count);
    }

    public async Task<ArticleCommentSaveResult> AddCommentAsync(string slug, string userId, string? content, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var trimmed = (content ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            return new(ArticleCommentSaveStatus.InvalidInput, null,
                [new FieldError("Content", "required", "Write a comment before posting.")]);
        if (trimmed.Length > MaxCommentLength)
            return new(ArticleCommentSaveStatus.InvalidInput, null,
                [new FieldError("Content", "too_long", "A comment cannot exceed 2000 characters.")]);

        var articleId = await Published()
            .Where(a => a.Slug == slug)
            .Select(a => (int?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (articleId is not { } id)
            return new(ArticleCommentSaveStatus.NotFound);

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.UserName, u.Email })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null)
            return new(ArticleCommentSaveStatus.NotFound);

        var comment = new ArticleComment
        {
            ArticleId = id,
            UserId = userId,
            Content = trimmed,
            CreatedAt = time.GetUtcNow().UtcDateTime
        };
        db.ArticleComments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);

        var dto = new ArticleCommentDto(
            comment.Id,
            FormatAuthorName(user.UserName, user.Email),
            comment.Content,
            comment.CreatedAt,
            CanDelete: true);
        return new(ArticleCommentSaveStatus.Created, dto);
    }

    public async Task<ArticleCommentDeleteStatus> DeleteCommentAsync(string slug, int commentId, string userId,
        bool canModerate = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var articleId = await Published()
            .Where(a => a.Slug == slug)
            .Select(a => (int?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (articleId is not { } id)
            return ArticleCommentDeleteStatus.NotFound;

        var comment = await db.ArticleComments
            .SingleOrDefaultAsync(c => c.Id == commentId && c.ArticleId == id, cancellationToken);
        if (comment is null)
            return ArticleCommentDeleteStatus.NotFound;
        if (comment.UserId != userId && !canModerate)
            return ArticleCommentDeleteStatus.Forbidden;

        db.ArticleComments.Remove(comment);
        await db.SaveChangesAsync(cancellationToken);
        return ArticleCommentDeleteStatus.Deleted;
    }

    /// <summary>
    /// Nom public d’un membre sans exposer son adresse courriel : partie avant « @ », séparée en mots lisibles.
    /// </summary>
    public static string FormatAuthorName(string? userName, string? email)
    {
        var source = !string.IsNullOrWhiteSpace(userName) ? userName : email;
        if (string.IsNullOrWhiteSpace(source))
            return "SleepTrack";
        var at = source.IndexOf('@');
        var local = (at > 0 ? source[..at] : source).Trim();
        var words = local
            .Split(['.', '_', '-', '+'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(word => char.ToUpper(word[0], CultureInfo.InvariantCulture) + (word.Length > 1 ? word[1..] : ""))
            .ToArray();
        return words.Length > 0 ? string.Join(' ', words) : "SleepTrack";
    }

    private static async Task<IReadOnlyList<ArticleSummaryDto>> ToSummaries(IQueryable<Article> query, string? currentUserId,
        CancellationToken cancellationToken) =>
        await query
            .Select(a => new ArticleSummaryDto(
                a.Slug, a.Title, new ArticleFilterOptionDto(a.Type.Id, a.Type.Name), a.Summary, a.CoverImageUrl, a.PublishedAt!.Value,
                a.ArticleTags.OrderBy(at => at.Tag.Name).Select(at => new ArticleFilterOptionDto(at.Tag.Id, at.Tag.Name)).ToList(),
                a.Likes.Count(),
                a.Comments.Count(),
                currentUserId != null && a.Likes.Any(l => l.UserId == currentUserId)))
            .ToListAsync(cancellationToken);
}
