// Services/Equipment/EquipmentService.cs — produits affiliés avec EF Core, lecture seule sans suivi.
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Equipment;

namespace sleeptracker.Services;

public sealed partial class EquipmentService(ApplicationDbContext db, ILogger<EquipmentService> logger) : IEquipmentService
{
    // Liste blanche : aucun « % » (donc aucun encodage), « \ », espace, « ? » ni « # » ; aucun segment vide ou commençant par un point.
    [GeneratedRegex(@"^/img(/[A-Za-z0-9_-][A-Za-z0-9._-]*)+\z")]
    private static partial Regex LocalImagePath();

    /// <summary>Image de produit : adresse externe aux mêmes règles que le lien marchand, ou fichier local sous /img/.</summary>
    public static bool IsSafeImageUrl(string? url) =>
        IsSafeMerchantUrl(url) || (url is not null && !url.Contains("..", StringComparison.Ordinal) && LocalImagePath().IsMatch(url));

    /// <summary>
    /// Lien marchand affichable : URL absolue http ou https seulement. Un lien « javascript: », « data: » ou relatif
    /// enregistré par erreur n'est jamais écrit dans un href.
    /// </summary>
    public static bool IsSafeMerchantUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && !string.IsNullOrEmpty(uri.Host) && uri.UserInfo.Length == 0;

    /// <summary>Incrément atomique, sans historique visiteur. Une URL modifiée entre lecture et écriture ne sera pas suivie.</summary>
    public async Task<string?> RegisterAffiliateClickAsync(int id, CancellationToken cancellationToken = default)
    {
        var url = await db.Equipment.AsNoTracking().Where(e => e.Id == id).Select(e => e.AffiliateUrl).SingleOrDefaultAsync(cancellationToken);
        if (!IsSafeMerchantUrl(url)) return null;
        var updated = await db.Equipment.Where(e => e.Id == id && e.AffiliateUrl == url && e.AffiliateClickCount < long.MaxValue)
            .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.AffiliateClickCount, e => e.AffiliateClickCount + 1), cancellationToken);
        return updated == 1 ? url : null;
    }

    public Task<EquipmentListDto> GetListAsync(int? categoryId, CancellationToken cancellationToken = default) =>
        GetListByCategoriesAsync(categoryId is { } id ? [id] : null, cancellationToken);

    public async Task<EquipmentListDto> GetListByCategoriesAsync(IEnumerable<int>? categoryIds, CancellationToken cancellationToken = default)
    {
        var categories = await db.EquipmentCategories.AsNoTracking()
            .Where(c => c.Equipment.Any())
            .OrderBy(c => c.Name)
            .Select(c => new EquipmentCategoryDto(c.Id, c.Name))
            .ToListAsync(cancellationToken);

        // Les identifiants inconnus ou sans produit (lien modifié à la main) sont ignorés plutôt que d'afficher une liste vide trompeuse
        var validIds = categories.Select(c => c.Id).ToHashSet();
        var selected = (categoryIds ?? [])
            .Where(validIds.Contains)
            .Distinct()
            .ToList();

        var query = db.Equipment.AsNoTracking();
        if (selected.Count > 0)
            query = query.Where(e => selected.Contains(e.CategoryId));

        var items = await query
            .OrderBy(e => e.DisplayOrder).ThenBy(e => e.Name)
            .Select(e => new EquipmentItemDto(e.Id, e.Name, e.Description, e.ImageUrl, e.AffiliateUrl,
                new EquipmentCategoryDto(e.Category.Id, e.Category.Name)))
            .ToListAsync(cancellationToken);

        // Un produit sans lien marchand valide n'est pas proposé (son bouton « Voir chez le marchand » ne mènerait nulle part)
        foreach (var invalid in items.Where(i => !IsSafeMerchantUrl(i.AffiliateUrl)))
            logger.LogWarning("Produit {Id} masqué : lien marchand absent ou non http(s).", invalid.Id);
        items = items.Where(i => IsSafeMerchantUrl(i.AffiliateUrl)).ToList();

        return new EquipmentListDto { Items = items, Categories = categories, SelectedCategoryIds = selected };
    }
}
