namespace sleeptracker.Models;

// Table de référence : remplace l'ancien texte libre Article.Type.
// Ajouter un type = ajouter une ligne, sans migration.
public class ArticleType
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ICollection<Article> Articles { get; set; } = new List<Article>();
}
