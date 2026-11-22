namespace sleeptracker.Models;

// Remplace l'ancien texte libre Article.Tags (valeurs séparées par des virgules).
public class Tag
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ICollection<ArticleTag> ArticleTags { get; set; } = new List<ArticleTag>();
}
