using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Data.Seed;

/// <summary>Trente journées synthétiques, avec 2 à 6 inscriptions, achats et PDF par jour.</summary>
public static class ManualDailyStatistics
{
    public static readonly DateOnly From = new(2026, 11, 2);
    public static readonly DateOnly To = new(2026, 12, 1);

    public static async Task SeedAsync(IServiceProvider services, bool generateReports = true)
    {
        using var scope = services.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
            throw new InvalidOperationException("Statistiques fictives interdites hors développement.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var scores = scope.ServiceProvider.GetRequiredService<ISleepScoreService>();
        var generator = scope.ServiceProvider.GetRequiredService<IReportGenerator>();
        for (var day = 0; day < 30; day++)
        {
            var date = From.AddDays(day);
            var count = 2 + (day * 7 + day / 6) % 5;
            for (var slot = 1; slot <= count; slot++)
            {
                var id = $"manual78-daily-{date:yyyyMMdd}-{slot:00}";
                var email = $"test-jour-{date:yyyyMMdd}-{slot:00}@sleeptracker.example";
                var at = date.ToDateTime(new TimeOnly(0, slot), DateTimeKind.Utc);
                await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync();
                    if (await db.Users.AnyAsync(u => u.Id == id || u.NormalizedEmail == email.ToUpperInvariant())) return;
                    var user = new AppUser { Id = id, UserName = email, Email = email, EmailConfirmed = true,
                        DateOfBirth = new(1995, 1, 1), Timezone = "America/Toronto", TargetSleepHours = 8,
                        Goal = "Démonstration — statistiques quotidiennes", CreatedAt = at, UpdatedAt = at, Status = AccountStatus.Active };
                    var created = await users.CreateAsync(user, ManualTestData.Password);
                    if (!created.Succeeded) throw new InvalidOperationException("Création du compte quotidien impossible.");
                    if (!(await users.AddToRoleAsync(user, "User")).Succeeded) throw new InvalidOperationException("Attribution du rôle impossible.");
                    db.UserPreferences.Add(new() { UserId = id, PreferredLanguage = "fr" });
                    var amount = 10 * (1 + (day + slot) % 5);
                    db.CreditTransactions.Add(new() { UserId = id, Type = CreditTransactionType.Purchase, Amount = amount,
                        Balance = amount, ReferenceId = $"manual78:daily:{date:yyyyMMdd}:{slot}", CreatedAt = at.AddMinutes(5) });
                    db.AuditLogs.AddRange(
                        new AuditLog { PerformedByUserId = id, AffectedUserId = id, Action = AuditAction.CreateAccount, Category = AuditCategory.UserManagement,
                            CreatedAt = at, Details = "Démonstration — inscription quotidienne fictive" },
                        new AuditLog { PerformedByUserId = id, Action = AuditAction.PurchaseCredits, Category = AuditCategory.Credit,
                            CreatedAt = at.AddMinutes(5), Details = "Démonstration — achat quotidien fictif, aucun paiement" });
                    for (var offset = 0; date.AddDays(offset) <= To; offset++)
                        if (offset == 0 || (offset + slot + day) % 3 == 0)
                            db.AccountActivityDays.Add(new() { UserId = id, Date = date.AddDays(offset) });
                    for (var night = 1; night <= 7; night++)
                    {
                        db.SleepEntries.Add(new() { UserId = id, Date = date.AddDays(-night), RecordedTimeZoneId = "America/Toronto", Bedtime = new(22 + slot % 2, night % 4 * 15),
                            WakeTime = new(6 + night % 3, 0), SleepOnsetMinutes = 10 + night % 3 * 5, Awakenings = night % 3,
                            QualityRating = 5 + (day + night) % 6, RefreshmentRating = 4 + (day + night) % 7,
                            Notes = "Démonstration — saisie rétrospective fictive", CreatedAt = at.AddMinutes(6) });
                        db.HabitEntries.Add(new() { UserId = id, Date = date.AddDays(-night), RecordedTimeZoneId = "America/Toronto", CaffeineLastTime = new(14, 0),
                            ScreenMinutesBeforeBed = night % 4 * 20, ExerciseMinutes = night % 3 * 15, StressLevel = 3 + night % 5,
                            Notes = "Démonstration — saisie rétrospective fictive" });
                    }
                    await db.SaveChangesAsync();
                    await tx.CommitAsync();
                });
                // Une collision de courriel avec un compte existant ne permet jamais de modifier celui-ci.
                if (!await db.Users.AnyAsync(u => u.Id == id && u.Email == email)) continue;
                if (!generateReports) continue;
                if (await db.Reports.AnyAsync(r => r.UserId == id && r.DateRangeStart == date.AddDays(-7) && r.DateRangeEnd == date.AddDays(-1))) continue;
                await scores.RecalculateAllAsync(id);
                var report = new Report { UserId = id, DateRangeStart = date.AddDays(-7), DateRangeEnd = date.AddDays(-1), CreatedAt = at.AddMinutes(10) };
                db.Reports.Add(report);
                await db.SaveChangesAsync();
                var reportId = report.Id;
                await generator.GenerateAsync(reportId, "fr");
                if (!await db.Reports.AnyAsync(r => r.Id == reportId && r.PdfPath != null))
                    throw new InvalidOperationException("Génération du PDF quotidien fictif impossible.");
                await db.AuditLogs.Where(a => a.PerformedByUserId == id && a.Action == AuditAction.GenerateReport)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.CreatedAt, at.AddMinutes(10)));
            }
        }
        // Série de consultations dédiée : aucune réécriture des compteurs déjà collectés.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync();
            if (!await db.SiteActivityCollections.AnyAsync(c => c.Id == 79))
                db.SiteActivityCollections.Add(new() { Id = 79, StartedAt = From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) });
            const string slug = "demonstration-statistiques-quotidiennes-78";
            var article = await db.Articles.SingleOrDefaultAsync(a => a.Slug == slug);
            if (article is null)
            {
                article = new() { AuthorUserId = "manual78-daily-20261102-01", TypeId = 1, Slug = slug, Title = "Démonstration — activité quotidienne",
                    Summary = "Contenu fictif pour les graphiques de test.", Body = "Cet article sert uniquement à la démonstration des statistiques.",
                    Status = ArticleStatus.Published, PublishedAt = From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) };
                db.Articles.Add(article);
                await db.SaveChangesAsync();
            }
            if (article.AuthorUserId == "manual78-daily-20261102-01")
                for (var day = 0; day < 30; day++)
                {
                    var date = From.AddDays(day);
                    if (!await db.ArticleVisitDays.AnyAsync(v => v.ArticleId == article.Id && v.Date == date))
                        db.ArticleVisitDays.Add(new() { ArticleId = article.Id, Date = date, Views = 30 + day * 3 + (day * 17) % 70 });
                }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        });
    }
}
