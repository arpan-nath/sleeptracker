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
            var authorId = "manual78-003";
            if (await db.Users.AnyAsync(u => u.Id == authorId))
            {
                var types = await db.ArticleTypes.Select(t => t.Id).Order().ToArrayAsync();
                for (var i = 1; i <= 24; i++)
                {
                    var slug = $"demonstration-manuelle-78-{i:00}";
                    if (await db.Articles.AnyAsync(a => a.Slug == slug)) continue;
                    var status = (i % 4) switch { 0 => ArticleStatus.Draft, 1 => ArticleStatus.Published, 2 => ArticleStatus.Submitted, _ => ArticleStatus.Rejected };
                    db.Articles.Add(new() { AuthorUserId = authorId, Slug = slug, Title = $"Démonstration {i:00} — Sommeil et habitudes",
                        Summary = "Contenu fictif destiné aux tests de navigation, de recherche et de modération.",
                        Body = "## Article de démonstration\n\nCe contenu fictif permet de tester la mise en page et le parcours éditorial.\n\n- Observer ses habitudes\n- Préparer sa routine\n\nIl ne s’agit pas d’un avis médical.",
                        TypeId = types[i % types.Length], Status = status, RequiresReview = true,
                        SubmissionToken = status == ArticleStatus.Submitted ? Guid.NewGuid().ToString("N") : null,
                        PublishedAt = status == ArticleStatus.Published ? now.AddDays(-i) : null,
                        RejectionReason = status == ArticleStatus.Rejected ? "Démonstration — préciser les sources avant de resoumettre." : null });
                }
            }
            var categories = await db.EquipmentCategories.Select(c => c.Id).Order().ToArrayAsync();
            for (var i = 1; i <= 18; i++)
            {
                var name = $"Démonstration {i:00} — Accessoire de repos";
                if (await db.Equipment.AnyAsync(e => e.Name == name)) continue;
                db.Equipment.Add(new() { Name = name, Description = "Produit fictif pour tester le catalogue et les actions administratives.",
                    AffiliateUrl = $"https://example.com/demo-{i}", CategoryId = categories[i % categories.Length],
                    DisplayOrder = 100 + i, AffiliateClickCount = i * 7 });
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });
        var scores = scope.ServiceProvider.GetRequiredService<ISleepScoreService>();
        for (var i = 1; i <= 12; i++) await scores.RecalculateAllAsync($"manual78-{i:000}");
    }
}
