// Services/Equipment/EquipmentService.cs — produits affiliés avec EF Core : lecture, suivi des clics et j’aime.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Models;

namespace sleeptracker.Services;

public sealed class EquipmentService(ApplicationDbContext db, ILogger<EquipmentService> logger, TimeProvider? time = null) : IEquipmentService
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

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

    public Task<EquipmentListDto> GetListAsync(int? categoryId, CancellationToken cancellationToken = default, string? currentUserId = null) =>
        GetListByCategoriesAsync(categoryId is { } id ? [id] : null, cancellationToken, currentUserId);

    public async Task<EquipmentListDto> GetListByCategoriesAsync(IEnumerable<int>? categoryIds, CancellationToken cancellationToken = default,
        string? currentUserId = null)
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

        // Nom et description dans la langue d'interface, sinon en français (#96) ; le tri suit le nom affiché
        var language = EquipmentLanguages.Current();
        var items = await query
            .Select(e => new
            {
                e.Id, e.DisplayOrder, e.ImageUrl, e.AffiliateUrl, CategoryId = e.Category.Id, CategoryName = e.Category.Name,
                Name = e.Translations.Where(t => t.Language == language).Select(t => t.Name).FirstOrDefault() ?? e.Name,
                Description = e.Translations.Where(t => t.Language == language).Select(t => t.Description).FirstOrDefault() ?? e.Description,
                Language = e.Translations.Any(t => t.Language == language) ? language! : "fr",
                LikeCount = e.Likes.Count(),
                LikedByCurrentUser = currentUserId != null && e.Likes.Any(l => l.UserId == currentUserId)
            })
            .OrderBy(e => e.DisplayOrder).ThenBy(e => e.Name)
            .Select(e => new EquipmentItemDto(e.Id, e.Name, e.Description, e.ImageUrl, e.AffiliateUrl,
                new EquipmentCategoryDto(e.CategoryId, e.CategoryName), e.Language, e.LikeCount, e.LikedByCurrentUser))
            .ToListAsync(cancellationToken);

        // Un produit sans lien marchand valide n'est pas proposé (son bouton « Voir chez le marchand » ne mènerait nulle part)
        foreach (var invalid in items.Where(i => !IsSafeMerchantUrl(i.AffiliateUrl)))
            logger.LogWarning("Produit {Id} masqué : lien marchand absent ou non http(s).", invalid.Id);
        items = items.Where(i => IsSafeMerchantUrl(i.AffiliateUrl)).ToList();

        return new EquipmentListDto { Items = items, Categories = categories, SelectedCategoryIds = selected };
    }

    public async Task<EquipmentLikeStatusDto?> ToggleLikeAsync(int id, string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var url = await db.Equipment.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => e.AffiliateUrl)
            .SingleOrDefaultAsync(cancellationToken);
        if (!IsSafeMerchantUrl(url))
            return null;

        var existing = await db.EquipmentLikes
            .SingleOrDefaultAsync(l => l.EquipmentId == id && l.UserId == userId, cancellationToken);

        bool liked;
        if (existing is not null)
        {
            db.EquipmentLikes.Remove(existing);
            await db.SaveChangesAsync(cancellationToken);
            liked = false;
        }
        else
        {
            db.EquipmentLikes.Add(new EquipmentLike
            {
                EquipmentId = id,
                UserId = userId,
                CreatedAt = _time.GetUtcNow().UtcDateTime
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                liked = true;
            }
            catch (DbUpdateException)
            {
                // Double-clic concurrent : l'index unique (UserId, EquipmentId) a déjà enregistré le j'aime
                db.ChangeTracker.Clear();
                liked = await db.EquipmentLikes.AsNoTracking()
                    .AnyAsync(l => l.EquipmentId == id && l.UserId == userId, cancellationToken);
            }
        }

        var count = await db.EquipmentLikes.AsNoTracking()
            .CountAsync(l => l.EquipmentId == id, cancellationToken);
        return new EquipmentLikeStatusDto(liked, count);
    }
}
