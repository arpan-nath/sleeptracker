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
    public DateTime? PublishedAt { get; set; }
    public bool IsFeatured { get; set; }
    public ICollection<ArticleComment> Comments { get; set; } = new List<ArticleComment>();
    public ICollection<ArticleLike> Likes { get; set; } = new List<ArticleLike>();
    public ICollection<ArticleTag> ArticleTags { get; set; } = new List<ArticleTag>();
}
