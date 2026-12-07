using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Data.Seed;

/// <summary>Jeu manuel explicite, réservé au développement. Ne modifie jamais un compte déjà présent.</summary>
public static class ManualTestData
{
    public const string Password = "SleepTracker123!";
    private const string ArticleAuthorId = "manual78-003", ArticleSlugPrefix = "demonstration-manuelle-78-",
        ProductUrlPrefix = "https://example.com/demo-";
    private const int ArticleCount = 24, ProductCount = 18;

    private static string ArticleSlug(int i) => $"{ArticleSlugPrefix}{i:00}";
    private static string ArticleCover(int i) => DemoArticles.CoverUrls[i % DemoArticles.CoverUrls.Count];
    private static string ProductName(int i) => $"Démonstration {i:00} — Accessoire de repos";
    private static string ProductUrl(int i) => $"{ProductUrlPrefix}{i}";

    // Image d'un produit du jeu selon sa catégorie (Id de ReferenceData) ; null pour une catégorie inconnue
    private static string? ProductImage(int categoryId) => categoryId switch
    {
        1 => DemoEquipment.Image("masque-de-nuit"),                // Accessoire
        2 => DemoEquipment.Image("oreiller-memoire-de-forme"),     // Literie
        3 => DemoEquipment.Image("diffuseur-huiles-essentielles"), // Aromathérapie
        4 => DemoEquipment.Image("rideaux-occultants"),            // Environnement
        5 => DemoEquipment.Image("reveil-lumineux"),               // Réveil
        6 => DemoEquipment.Image("tisane-du-soir"),                // Complément
        _ => null
    };

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
            throw new InvalidOperationException("Le jeu de test manuel est réservé au développement.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            for (var i = 1; i <= 36; i++)
            {
                var id = $"manual78-{i:000}";
                var email = $"test-{i:000}@sleeptracker.example";
                if (await db.Users.AnyAsync(u => u.Id == id || u.NormalizedEmail == email.ToUpperInvariant())) continue;
                var user = new AppUser
                {
                    Id = id, UserName = email, Email = email, EmailConfirmed = true,
                    DateOfBirth = new(1985 + i % 20, 1 + i % 12, 1 + i % 27), Timezone = "America/Toronto",
                    TargetSleepHours = 7 + i % 3 * .5m, Goal = "Démonstration — tester le suivi et l’administration",
                    CreatedAt = now.AddDays(-35 - i * 2), UpdatedAt = now.AddDays(-i % 7),
                    Status = i % 9 == 0 ? AccountStatus.Deactivated : i % 6 == 0 ? AccountStatus.Suspended : AccountStatus.Active
                };
                var result = await users.CreateAsync(user, Password);
                if (!result.Succeeded) throw new InvalidOperationException("Création du jeu de test impossible : " + string.Join(",", result.Errors.Select(e => e.Code)));
                var roleResult = await users.AddToRolesAsync(user, i % 3 == 0 ? ["User", "Redacteur"] : ["User"]);
                if (!roleResult.Succeeded) throw new InvalidOperationException("Rôles du jeu de test impossibles.");
                db.UserPreferences.Add(new() { UserId = id, PreferredLanguage = new[] { "fr", "en", "es" }[i % 3] });
                db.CreditTransactions.Add(new() { UserId = id, Type = CreditTransactionType.Purchase, Amount = 10 + i % 4 * 10,
                    Balance = 10 + i % 4 * 10, ReferenceId = $"manual78:achat:{i}", CreatedAt = now.AddDays(-i % 30) });
                for (var eventIndex = 0; eventIndex < 3; eventIndex++)
                    db.AuditLogs.Add(new() { PerformedByUserId = id, AffectedUserId = id,
                        Action = eventIndex == 0 ? AuditAction.CreateAccount : eventIndex == 1 ? AuditAction.Login : AuditAction.UpdateProfile,
                        Category = eventIndex == 1 ? AuditCategory.Authentication : AuditCategory.UserManagement,
                        Details = "Démonstration — événement fictif pour tests manuels", CreatedAt = now.AddDays(-i % 30).AddHours(-eventIndex) });
                if (i > 12) continue;
                for (var day = 1; day <= 30; day++)
                {
                    var date = today.AddDays(-day);
                    db.SleepEntries.Add(new() { UserId = id, Date = date, RecordedTimeZoneId = "America/Toronto", Bedtime = new(21 + (i + day) % 3, day % 4 * 15),
                        WakeTime = new(6 + (i + day) % 2, day % 3 * 15), SleepOnsetMinutes = 5 + day % 5 * 5,
                        Awakenings = day % 4, QualityRating = 5 + day % 6, RefreshmentRating = 4 + day % 7,
                        Notes = "Démonstration — nuit fictive", CreatedAt = date.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc) });
                    db.HabitEntries.Add(new() { UserId = id, Date = date, RecordedTimeZoneId = "America/Toronto", CaffeineLastTime = new(12 + day % 5, 0),
                        AlcoholDrinks = day % 7 == 0 ? 1 : 0, ScreenMinutesBeforeBed = day % 5 * 15,
                        ExerciseMinutes = day % 4 * 20, StressLevel = 2 + day % 7, NapMinutes = day % 6 == 0 ? 20 : 0,
                        Notes = "Démonstration — habitudes fictives" });
                }
            }
            await db.SaveChangesAsync();
            if (await db.Users.AnyAsync(u => u.Id == ArticleAuthorId))
            {
                var types = await db.ArticleTypes.Select(t => t.Id).Order().ToArrayAsync();
                for (var i = 1; i <= ArticleCount; i++)
                {
                    var slug = ArticleSlug(i);
                    if (await db.Articles.AnyAsync(a => a.Slug == slug)) continue;
                    var status = (i % 4) switch { 0 => ArticleStatus.Draft, 1 => ArticleStatus.Published, 2 => ArticleStatus.Submitted, _ => ArticleStatus.Rejected };
                    db.Articles.Add(new() { AuthorUserId = ArticleAuthorId, Slug = slug, Title = $"Démonstration {i:00} — Sommeil et habitudes",
                        Summary = "Contenu fictif destiné aux tests de navigation, de recherche et de modération.",
                        Body = "## Article de démonstration\n\nCe contenu fictif permet de tester la mise en page et le parcours éditorial.\n\n- Observer ses habitudes\n- Préparer sa routine\n\nIl ne s’agit pas d’un avis médical.",
                        TypeId = types[i % types.Length], CoverImageUrl = ArticleCover(i), Status = status, RequiresReview = true,
                        SubmissionToken = status == ArticleStatus.Submitted ? Guid.NewGuid().ToString("N") : null,
                        PublishedAt = status == ArticleStatus.Published ? now.AddDays(-i) : null,
                        RejectionReason = status == ArticleStatus.Rejected ? "Démonstration — préciser les sources avant de resoumettre." : null });
                }
            }
            var categories = await db.EquipmentCategories.Select(c => c.Id).Order().ToArrayAsync();
            for (var i = 1; i <= ProductCount; i++)
            {
                var name = ProductName(i);
                if (await db.Equipment.AnyAsync(e => e.Name == name)) continue;
                var category = categories[i % categories.Length];
                db.Equipment.Add(new() { Name = name, Description = "Produit fictif pour tester le catalogue et les actions administratives.",
                    AffiliateUrl = ProductUrl(i), CategoryId = category, ImageUrl = ProductImage(category),
                    DisplayOrder = 100 + i, AffiliateClickCount = i * 7 });
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });
        var scores = scope.ServiceProvider.GetRequiredService<ISleepScoreService>();
        for (var i = 1; i <= 12; i++) await scores.RecalculateAllAsync($"manual78-{i:000}");
    }

    // Complète l'image manquante (null ou blanche) des produits et articles du jeu manuel, sans écraser celle d'un
    // admin (#102). Seuls les éléments du jeu sont touchés : produit au nom ET au lien du jeu, article au slug du jeu
    // écrit par le compte manuel. Préfixe filtré en base (SQL Server et SQLite), le reste en mémoire.
    public static async Task FillMissingImagesAsync(ApplicationDbContext db)
    {
        var products = Enumerable.Range(1, ProductCount).ToDictionary(ProductName, ProductUrl);
        foreach (var product in await db.Equipment.Where(e => e.AffiliateUrl.StartsWith(ProductUrlPrefix)).ToListAsync())
            if (products.GetValueOrDefault(product.Name) == product.AffiliateUrl && string.IsNullOrWhiteSpace(product.ImageUrl)
                && ProductImage(product.CategoryId) is { } image)
                product.ImageUrl = image;

        var covers = Enumerable.Range(1, ArticleCount).ToDictionary(ArticleSlug, ArticleCover);
        foreach (var article in await db.Articles
                     .Where(a => a.AuthorUserId == ArticleAuthorId && a.Slug.StartsWith(ArticleSlugPrefix)).ToListAsync())
            if (covers.TryGetValue(article.Slug, out var cover) && string.IsNullOrWhiteSpace(article.CoverImageUrl))
                article.CoverImageUrl = cover;

        await db.SaveChangesAsync();
    }
}
