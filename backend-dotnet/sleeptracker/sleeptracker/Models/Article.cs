namespace sleeptracker.Models;

public class Article
{
    public int Id { get; set; }
    public string AuthorUserId { get; set; } = string.Empty;
    public AppUser Author { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int TypeId { get; set; }
    public ArticleType Type { get; set; } = null!;
    public string Summary { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public sleeptracker.Enums.ArticleStatus Status { get; set; }
    // Fixé à la création via l'espace rédacteur, même si les rôles de l'auteur changent ensuite.
    public bool RequiresReview { get; set; }
    public string? SubmissionToken { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime? PublishedAt { get; set; }
    public bool IsFeatured { get; set; }
    public ICollection<ArticleComment> Comments { get; set; } = new List<ArticleComment>();
    public ICollection<ArticleLike> Likes { get; set; } = new List<ArticleLike>();
    public ICollection<ArticleTag> ArticleTags { get; set; } = new List<ArticleTag>();
}
