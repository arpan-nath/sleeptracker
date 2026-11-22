// Services/Articles/ArticleBodyParser.cs — découpe le corps d'un article (Body) en blocs de texte brut.
// Format accepté : paragraphes séparés par une ligne vide, « ## Titre », listes « - élément ».
// Rien n'est interprété comme du HTML : la vue encode chaque texte (pas de Html.Raw sur le contenu).
using sleeptracker.DTOs.Articles;

namespace sleeptracker.Services;

public static class ArticleBodyParser
{
    public static IReadOnlyList<ArticleBlockDto> Parse(string? body)
    {
        var blocks = new List<ArticleBlockDto>();
        if (string.IsNullOrWhiteSpace(body))
            return blocks;

        var paragraph = new List<string>();
        var items = new List<string>();

        void FlushParagraph()
        {
            if (paragraph.Count > 0)
                blocks.Add(new ArticleBlockDto(ArticleBlockKind.Paragraph, string.Join(' ', paragraph), []));
            paragraph.Clear();
        }

        void FlushList()
        {
            if (items.Count > 0)
                blocks.Add(new ArticleBlockDto(ArticleBlockKind.List, string.Empty, items.ToList()));
            items.Clear();
        }

        foreach (var raw in body.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                FlushParagraph();
                FlushList();
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                FlushParagraph();
                FlushList();
                blocks.Add(new ArticleBlockDto(ArticleBlockKind.Heading, line[3..].Trim(), []));
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                FlushParagraph();
                items.Add(line[2..].Trim());
            }
            else
            {
                FlushList();
                paragraph.Add(line);
            }
        }

        FlushParagraph();
        FlushList();
        return blocks;
    }
}
