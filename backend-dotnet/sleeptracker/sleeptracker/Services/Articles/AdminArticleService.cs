using System.Linq.Expressions;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Common;
using sleeptracker.Models;
using sleeptracker.Enums;
using sleeptracker.Services.Validation;

namespace sleeptracker.Services;

public sealed partial class AdminArticleService(ApplicationDbContext db, TimeProvider time) : IAdminArticleService, IWriterArticleService
{
    private static readonly Expression<Func<Article, AdminArticleDto>> Projection = a => new(
        a.Id, a.Title, a.Slug, a.TypeId, a.Summary, a.Body, a.CoverImageUrl, a.PublishedAt,
        a.ArticleTags.OrderBy(t => t.Tag.Name).Select(t => t.Tag.Name).ToList(), a.Status, a.RequiresReview, a.RejectionReason, a.AuthorUserId, a.SubmissionToken,
        a.Likes.Count(), a.Comments.Count());

    private IQueryable<Article> Filtered(string? search = null, string? state = null, int? typeId = null)
    {
        var term = (search ?? "").Trim().ToUpperInvariant();
        var query = db.Articles.AsNoTracking();
        if (term.Length > 0) query = query.Where(a => a.Title.ToUpper().Contains(term) || a.Slug.ToUpper().Contains(term));
        if (typeId.HasValue) query = query.Where(a => a.TypeId == typeId);
        var now = time.GetUtcNow().UtcDateTime;
        if (state == "Scheduled") query = query.Where(a => a.Status == ArticleStatus.Published && a.PublishedAt > now);
        else if (Enum.TryParse<ArticleStatus>(state, out var status))
        {
            query = query.Where(a => a.Status == status);
            if (status == ArticleStatus.Published) query = query.Where(a => a.PublishedAt <= now);
        }
        return query;
    }

    public async Task<IReadOnlyList<AdminArticleDto>> GetListAsync(CancellationToken cancellationToken = default, string? search = null, string? state = null, int? typeId = null) =>
        await Filtered(search, state, typeId).OrderBy(a => a.Title).ThenBy(a => a.Id).Select(Projection).ToListAsync(cancellationToken);

    public async Task<AdminCatalogPage<AdminArticleDto>> GetPageAsync(int page, CancellationToken ct = default, string? search = null, string? state = null, int? typeId = null)
    {
        var query = Filtered(search, state, typeId);
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / 20d));
        page = Math.Clamp(page, 1, pages);
        var items = await query.OrderBy(a => a.Title).ThenBy(a => a.Id).Skip((page - 1) * 20).Take(20).Select(Projection).ToListAsync(ct);
        return new(items, page, pages, total);
    }

    public Task<AdminArticleDto?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.Articles.AsNoTracking().Where(a => a.Id == id).Select(Projection).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ArticleFilterOptionDto>> GetTypesAsync(CancellationToken cancellationToken = default) =>
        await db.ArticleTypes.AsNoTracking().OrderBy(t => t.Name).Select(t => new ArticleFilterOptionDto(t.Id, t.Name)).ToListAsync(cancellationToken);

    public async Task<SaveResult<ArticleSaveStatus>> SaveAsync(string authorUserId, SaveArticleCommand command, CancellationToken cancellationToken = default)
        => await SaveCoreAsync(authorUserId, command, false, cancellationToken);

    private async Task<SaveResult<ArticleSaveStatus>> SaveCoreAsync(string authorUserId, SaveArticleCommand command, bool writer, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authorUserId);
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();
        var title = command.Title?.Trim() ?? "";
        var slug = string.IsNullOrWhiteSpace(command.Slug) ? ArticleSlug.FromTitle(title) : command.Slug.Trim().ToLowerInvariant();
        var summary = command.Summary?.Trim() ?? "";
        var body = command.Body?.Trim() ?? "";
        var cover = string.IsNullOrWhiteSpace(command.CoverImageUrl) ? null : command.CoverImageUrl.Trim();
        var tags = (command.Tags ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim().ToLowerInvariant()).Distinct().ToArray();
        var errors = new List<FieldError>();
        if (title.Length is 0 or > 200) errors.Add(new("Title", "invalid_length", "A title of 1 to 200 characters is required."));
        if (slug.Length is 0 or > 200 || !ValidSlug().IsMatch(slug)) errors.Add(new("Slug", "invalid_slug", "Use lowercase letters, digits and single hyphens for the slug."));
        if (summary.Length is 0 or > 1000) errors.Add(new("Summary", "invalid_length", "A summary of 1 to 1000 characters is required."));
        if (body.Length == 0) errors.Add(new("Body", "required", "The article body is required."));
        if (Html().IsMatch(body)) errors.Add(new("Body", "html_forbidden", "Use plain text, headings and lists, without HTML."));
        if (cover is not null && (cover.Length > 1000 || !ImageUrlRules.IsAllowed(cover)))
            errors.Add(new("CoverImageUrl", "invalid_url", "Use an HTTP or HTTPS image URL without credentials, or a path starting with /img/ that contains only unaccented letters, digits, hyphens, underscores and dots."));
        if (tags.Any(t => t.Length > 100)) errors.Add(new("Tags", "too_long", "Each tag must contain at most 100 characters."));
        if (!await db.ArticleTypes.AnyAsync(t => t.Id == command.TypeId, cancellationToken))
            errors.Add(new("TypeId", "unknown_type", "Select an existing article type."));
        if (errors.Count > 0) return new(ArticleSaveStatus.InvalidInput, errors);

        var article = command.Id is { } id
            ? await db.Articles.Include(a => a.ArticleTags).SingleOrDefaultAsync(a => a.Id == id, cancellationToken) : null;
        if (command.Id is not null && article is null) return ArticleSaveStatus.NotFound;
        if (article is not null && (writer
            ? article.AuthorUserId != authorUserId || !article.RequiresReview || article.Status is ArticleStatus.Submitted or ArticleStatus.Published
            : article.RequiresReview)) return ArticleSaveStatus.Forbidden;
        if (await db.Articles.AnyAsync(a => a.Slug == slug && a.Id != (command.Id ?? 0), cancellationToken)) return DuplicateSlug();
        if (article is null && !await db.Users.AnyAsync(u => u.Id == authorUserId, cancellationToken)) return ArticleSaveStatus.NotFound;

        // L'article, les nouveaux tags et leurs liaisons sont sauvegardés ensemble.
        var knownTags = await db.Tags.Where(t => tags.Contains(t.Name.ToLower())).ToListAsync(cancellationToken);
        if (article is null)
        {
            article = new Article { AuthorUserId = authorUserId, RequiresReview = writer, Status = ArticleStatus.Draft };
            db.Articles.Add(article);
        }
        article.Title = title; article.Slug = slug; article.TypeId = command.TypeId;
        article.Summary = summary; article.Body = body; article.CoverImageUrl = cover;
        var desired = tags.Select(name => knownTags.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? new Tag { Name = name }).ToList();
        foreach (var link in article.ArticleTags.Where(link => !desired.Any(t => t.Id != 0 && t.Id == link.TagId)).ToList())
            db.ArticleTags.Remove(link);
        foreach (var tag in desired.Where(t => t.Id == 0 || !article.ArticleTags.Any(link => link.TagId == t.Id)))
            article.ArticleTags.Add(new ArticleTag { Tag = tag });
        try
        {
            var now = time.GetUtcNow().UtcDateTime;
            if (command.Id is null)
                await AuditTrail.SaveCreationAsync(db, authorUserId, AuditAction.CreateArticle, AuditCategory.Article,
                    () => new { ArticleId = article.Id, Slug = slug }, cancellationToken, now);
            else
            {
                AuditTrail.Add(db, authorUserId, AuditAction.UpdateArticle, AuditCategory.Article, new { ArticleId = article.Id, Slug = slug }, now);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return ArticleSaveStatus.Conflict;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // L'index unique protège également deux envois simultanés.
            db.ChangeTracker.Clear();
            if (await db.Articles.AnyAsync(a => a.Slug == slug && a.Id != (command.Id ?? 0), cancellationToken)) return DuplicateSlug();
            return new(ArticleSaveStatus.Conflict, [new("Tags", "conflict", "The tags changed during saving. Please try again.")]);
        }
        return ArticleSaveStatus.Saved;
    }

    public async Task<bool> SetPublishedAsync(int id, bool published, CancellationToken cancellationToken = default, string? actorId = null)
    {
        var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (article is null) return false;
        // Une publication de rédacteur passe exclusivement par l'examen explicite.
        if (article.RequiresReview && (published || article.Status != ArticleStatus.Published)) return false;
        var now = time.GetUtcNow().UtcDateTime;
        // Un article planifié porte déjà Published mais n’est pas encore visible : Publier doit avancer sa date.
        if (published && article.Status == ArticleStatus.Published && article.PublishedAt <= now) return true;
        if (!published && article.Status != ArticleStatus.Published) return true;
        article.Status = published ? ArticleStatus.Published : ArticleStatus.Draft;
        article.RejectionReason = null;
        if (!published) article.PublishedAt = null;
        else if (article.PublishedAt is null || article.PublishedAt > now) article.PublishedAt = now;
        AuditTrail.Add(db, actorId, published ? AuditAction.PublishArticle : AuditAction.UnpublishArticle,
            AuditCategory.Article, new { ArticleId = id }, time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default, string? actorId = null)
    {
        var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (article is null) return false;
        db.Articles.Remove(article);
        AuditTrail.Add(db, actorId, AuditAction.DeleteArticle, AuditCategory.Article, new { ArticleId = id }, time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<AdminArticleCommentsDto?> GetCommentsAsync(int articleId, CancellationToken cancellationToken = default)
    {
        var article = await db.Articles.AsNoTracking()
            .Where(a => a.Id == articleId)
            .Select(a => new { a.Id, a.Title, a.Slug, LikeCount = a.Likes.Count() })
            .SingleOrDefaultAsync(cancellationToken);
        if (article is null) return null;

        var rawComments = await db.ArticleComments.AsNoTracking()
            .Where(c => c.ArticleId == articleId)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new { c.Id, c.User.UserName, c.User.Email, c.Content, c.CreatedAt })
            .ToListAsync(cancellationToken);

        var comments = rawComments
            .Select(c => new AdminArticleCommentDto(
                c.Id,
                ArticleService.FormatAuthorName(c.UserName, c.Email),
                c.Email ?? c.UserName ?? "",
                c.Content,
                c.CreatedAt))
            .ToList();

        return new AdminArticleCommentsDto(article.Id, article.Title, article.Slug, article.LikeCount, comments);
    }

    public async Task<bool> DeleteCommentAsync(int articleId, int commentId, CancellationToken cancellationToken = default, string? actorId = null)
    {
        var comment = await db.ArticleComments
            .SingleOrDefaultAsync(c => c.Id == commentId && c.ArticleId == articleId, cancellationToken);
        if (comment is null) return false;
        var affectedUserId = comment.UserId;
        db.ArticleComments.Remove(comment);
        AuditTrail.Add(db, actorId, AuditAction.ModerateComment, AuditCategory.Article,
            new { ArticleId = articleId, CommentId = commentId }, time.GetUtcNow().UtcDateTime, affectedUserId);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static SaveResult<ArticleSaveStatus> DuplicateSlug() => new(ArticleSaveStatus.DuplicateSlug,
        [new("Slug", "duplicate_slug", "An article already uses this slug.")]);
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidSlug();
    [GeneratedRegex(@"<\s*[!/?a-zA-Z][^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Html();
}
