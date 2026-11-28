using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace sleeptracker.Services;

public static partial class ArticleSlug
{
    public static string FromTitle(string title)
    {
        var text = (title ?? "").ToLowerInvariant().Replace("œ", "oe").Replace("æ", "ae").Normalize(NormalizationForm.FormD);
        var letters = new string(text.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        var slug = Separators().Replace(letters, "-").Trim('-');
        return slug[..Math.Min(200, slug.Length)].TrimEnd('-');
    }

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex Separators();
}
