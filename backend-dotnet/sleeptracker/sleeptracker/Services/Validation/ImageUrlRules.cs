using System.Text.RegularExpressions;

namespace sleeptracker.Services.Validation;

/// <summary>Adresse d'image saisie en administration ou par un rédacteur (produits et couvertures d'articles).</summary>
public static partial class ImageUrlRules
{
    // Liste blanche : aucun « % » (donc aucun encodage), « \ », espace, « ? » ni « # » ; aucun segment vide ou commençant par un point.
    [GeneratedRegex(@"^/img(/[A-Za-z0-9_-][A-Za-z0-9._-]*)+\z")]
    private static partial Regex LocalPath();

    /// <summary>Adresse externe aux mêmes règles que le lien marchand, ou fichier local sous /img/.</summary>
    public static bool IsAllowed(string? url) =>
        EquipmentService.IsSafeMerchantUrl(url) || (url is not null && !url.Contains("..", StringComparison.Ordinal) && LocalPath().IsMatch(url));
}
