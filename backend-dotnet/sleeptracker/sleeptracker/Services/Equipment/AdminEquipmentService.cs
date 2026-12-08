using sleeptracker.Enums;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Models;
using sleeptracker.Services.Validation;
namespace sleeptracker.Services;

public sealed class AdminEquipmentService(ApplicationDbContext db) : IAdminEquipmentService
{
    // Nom affiché dans la langue d'interface, sinon en français (#96) ; les traductions sont rendues pour le formulaire.
    private static Expression<Func<Equipment, AdminEquipmentDto>> Projection(string? language) => e => new(
        e.Id, e.Name, e.Description, e.ImageUrl, e.AffiliateUrl, e.CategoryId, e.Category.Name, e.DisplayOrder, e.AffiliateClickCount,
        e.Translations.Where(t => t.Language == language).Select(t => t.Name).FirstOrDefault() ?? e.Name,
        e.Translations.Any(t => t.Language == language) ? language! : "fr",
        e.Translations.Where(t => t.Language == "en").Select(t => t.Name).FirstOrDefault(),
        e.Translations.Where(t => t.Language == "en").Select(t => t.Description).FirstOrDefault(),
        e.Translations.Where(t => t.Language == "es").Select(t => t.Name).FirstOrDefault(),
        e.Translations.Where(t => t.Language == "es").Select(t => t.Description).FirstOrDefault());

    // La recherche porte sur le nom dans les trois langues
    private IQueryable<Equipment> Filtered(string? search = null, int? categoryId = null)
    {
        var term = (search ?? "").Trim().ToUpperInvariant();
        var query = db.Equipment.AsNoTracking();
        if (term.Length > 0)
            query = query.Where(e => e.Name.ToUpper().Contains(term) || e.Translations.Any(t => t.Name.ToUpper().Contains(term)));
        if (categoryId.HasValue) query = query.Where(e => e.CategoryId == categoryId);
        return query;
    }

    // Même ordre que la page publique : ordre d'affichage, puis nom affiché
    private static IQueryable<AdminEquipmentDto> Sorted(IQueryable<Equipment> query)
    {
        var language = EquipmentLanguages.Current();
        return query.OrderBy(e => e.DisplayOrder)
            .ThenBy(e => e.Translations.Where(t => t.Language == language).Select(t => t.Name).FirstOrDefault() ?? e.Name)
            .ThenBy(e => e.Id)
            .Select(Projection(language));
    }

    public async Task<IReadOnlyList<AdminEquipmentDto>> GetListAsync(CancellationToken ct = default, string? search = null, int? categoryId = null) =>
        await Sorted(Filtered(search, categoryId)).ToListAsync(ct);

    public async Task<AdminCatalogPage<AdminEquipmentDto>> GetPageAsync(int page, CancellationToken ct = default, string? search = null, int? categoryId = null)
    {
        var query = Filtered(search, categoryId);
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / 20d));
        page = Math.Clamp(page, 1, pages);
        var items = await Sorted(query).Skip((page - 1) * 20).Take(20).ToListAsync(ct);
        return new(items, page, pages, total);
    }

    public Task<AdminEquipmentDto?> GetAsync(int id, CancellationToken ct = default) =>
        db.Equipment.AsNoTracking().Where(e => e.Id == id).Select(Projection(EquipmentLanguages.Current())).SingleOrDefaultAsync(ct);
    public async Task<IReadOnlyList<EquipmentCategoryDto>> GetCategoriesAsync(CancellationToken ct = default) =>
        await db.EquipmentCategories.AsNoTracking().OrderBy(c => c.Name).Select(c => new EquipmentCategoryDto(c.Id, c.Name)).ToListAsync(ct);

    public async Task<SaveResult<EquipmentSaveStatus>> SaveAsync(SaveEquipmentCommand command, CancellationToken ct = default, string? actorId = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        ct.ThrowIfCancellationRequested();
        var name = command.Name?.Trim() ?? "";
        var description = command.Description?.Trim() ?? "";
        var affiliate = command.AffiliateUrl?.Trim() ?? "";
        var image = string.IsNullOrWhiteSpace(command.ImageUrl) ? null : command.ImageUrl.Trim();
        var errors = new List<FieldError>();
        if (name.Length is 0 or > 200) errors.Add(new("Name", "invalid_length", "A product name of 1 to 200 characters is required."));
        if (description.Length == 0) errors.Add(new("Description", "required", "A product description is required."));
        if (affiliate.Length > 1000 || !EquipmentService.IsSafeMerchantUrl(affiliate))
            errors.Add(new("AffiliateUrl", "invalid_url", "Use an HTTP or HTTPS affiliate URL without credentials."));
        if (image is not null && (image.Length > 1000 || !ImageUrlRules.IsAllowed(image)))
            errors.Add(new("ImageUrl", "invalid_url", "Use an HTTP or HTTPS image URL without credentials, or a path starting with /img/ that contains only unaccented letters, digits, hyphens, underscores and dots."));
        if (!await db.EquipmentCategories.AnyAsync(c => c.Id == command.CategoryId, ct))
            errors.Add(new("CategoryId", "unknown_category", "Select an existing product category."));
        var translations = new[]
        {
            Translation("en", command.NameEn, command.DescriptionEn, errors),
            Translation("es", command.NameEs, command.DescriptionEs, errors)
        };
        if (errors.Count > 0) return new(EquipmentSaveStatus.InvalidInput, errors);
        var product = command.Id is { } id ? await LoadAsync(id, ct) : null;
        if (command.Id is not null && product is null) return EquipmentSaveStatus.NotFound;
        if (product is null) { product = new Equipment(); db.Equipment.Add(product); }
        Apply(product, command, name, description, image, affiliate, translations);
        if (command.Id is null)
        {
            await AuditTrail.SaveCreationAsync(db, actorId, AuditAction.CreateEquipment, AuditCategory.Equipment,
                () => new { EquipmentId = product.Id }, ct);
            return EquipmentSaveStatus.Saved;
        }
        AuditTrail.Add(db, actorId, AuditAction.UpdateEquipment, AuditCategory.Equipment, new { EquipmentId = product.Id });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Un autre admin a ajouté la même langue (clé produit + langue) ou supprimé le produit entre la lecture et
            // l'écriture : on relit la fiche et on réapplique une fois, la dernière écriture gagne comme pour les autres champs.
            db.ChangeTracker.Clear();
            product = await LoadAsync(command.Id!.Value, ct);
            if (product is null) return EquipmentSaveStatus.NotFound;
            Apply(product, command, name, description, image, affiliate, translations);
            AuditTrail.Add(db, actorId, AuditAction.UpdateEquipment, AuditCategory.Equipment, new { EquipmentId = product.Id });
            await db.SaveChangesAsync(ct);
        }
        return EquipmentSaveStatus.Saved;
    }
    private Task<Equipment?> LoadAsync(int id, CancellationToken ct) =>
        db.Equipment.Include(e => e.Translations).SingleOrDefaultAsync(e => e.Id == id, ct);

    // Ne jamais écraser le compteur, IsFeatured ou IsSponsored avec des données du formulaire.
    private void Apply(Equipment product, SaveEquipmentCommand command, string name, string description, string? image,
        string affiliate, IEnumerable<(string Language, string Name, string Description)?> translations)
    {
        product.Name = name; product.Description = description; product.ImageUrl = image;
        product.AffiliateUrl = affiliate; product.CategoryId = command.CategoryId; product.DisplayOrder = command.DisplayOrder;
        foreach (var (language, translatedName, translatedDescription) in translations.Where(t => t is not null).Select(t => t!.Value))
        {
            var current = product.Translations.SingleOrDefault(t => t.Language == language);
            if (translatedName.Length == 0) { if (current is not null) product.Translations.Remove(current); continue; }
            if (current is null) product.Translations.Add(current = new EquipmentTranslation { Language = language });
            var changed = current.Name != translatedName || current.Description != translatedDescription;
            current.Name = translatedName; current.Description = translatedDescription;
            // Paire modifiée : nom et description écrits ensemble, pour que deux enregistrements simultanés ne mélangent
            // pas leurs paires. Paire inchangée : rien n'est écrit (l'édition simultanée d'un autre admin est gardée).
            var entry = db.Entry(current);
            if (changed && entry.State is EntityState.Unchanged or EntityState.Modified)
            {
                entry.Property(t => t.Name).IsModified = true;
                entry.Property(t => t.Description).IsModified = true;
            }
        }
    }

    // Traduction facultative : les deux champs absents (null) la laissent telle quelle (client à l'ancien format), les deux
    // champs vides la retirent, un seul champ rempli est refusé.
    private static (string Language, string Name, string Description)? Translation(string language, string? name, string? description, List<FieldError> errors)
    {
        if (name is null && description is null) return null;
        var (n, d) = (name?.Trim() ?? "", description?.Trim() ?? "");
        var (nameField, descriptionField, nameMissing, descriptionMissing) = language == "en"
            ? ("NameEn", "DescriptionEn", "Enter the English name, or clear the English description.", "Enter the English description, or clear the English name.")
            : ("NameEs", "DescriptionEs", "Enter the Spanish name, or clear the Spanish description.", "Enter the Spanish description, or clear the Spanish name.");
        if (n.Length > 200) errors.Add(new(nameField, "invalid_length", "Use 200 characters or fewer."));
        if (n.Length == 0 && d.Length > 0) errors.Add(new(nameField, "required", nameMissing));
        if (d.Length == 0 && n.Length > 0) errors.Add(new(descriptionField, "required", descriptionMissing));
        return (language, n, d);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default, string? actorId = null)
    {
        var product = await db.Equipment.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (product is null) return false;
        db.Equipment.Remove(product);
        AuditTrail.Add(db, actorId, AuditAction.DeleteEquipment, AuditCategory.Equipment, new { EquipmentId = id });
        await db.SaveChangesAsync(ct);
        return true;
    }
}
