using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Data.Seed;

/// <summary>Historique synthétique explicite. Les identifiants et marqueurs limitent les changements au jeu manuel.</summary>
public static class ManualTestHistory
{
    public static async Task SeedAsync(IServiceProvider services, bool generateReports = true)
    {
        using var scope = services.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
            throw new InvalidOperationException("Historique fictif interdit hors développement.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.UtcNow;
        // Une ancre persistée rend les réexécutions identiques, même un autre jour.
        var marker = await db.SiteActivityCollections.FindAsync(78);
        var anchor = marker is null ? now.Date : marker.StartedAt.AddDays(210).Date;
        var today = DateOnly.FromDateTime(anchor);
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync();
            if (!await db.SiteActivityCollections.AnyAsync(c => c.Id == 78))
                db.SiteActivityCollections.Add(new() { Id = 78, StartedAt = anchor.AddDays(-210) });
            for (var i = 1; i <= 36; i++)
            {
                var id = $"manual78-{i:000}";
                var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.Email == $"test-{i:000}@sleeptracker.example");
                if (user is null) continue;
                var age = i <= 12 ? 190 + i : new[] { 2, 4, 9, 16, 24, 37, 60, 90, 120, 165 }[(i * 7) % 10];
                user.CreatedAt = anchor.AddDays(-age).AddHours(8 + i % 12);
                var purchase = await db.CreditTransactions.SingleOrDefaultAsync(t => t.UserId == id && t.ReferenceId == $"manual78:achat:{i}");
                if (purchase is not null) purchase.CreatedAt = anchor.AddDays(-Math.Max(1, age - 1 - i % 9)).AddHours(12);
                var events = await db.AuditLogs.Where(a => a.PerformedByUserId == id && a.Details == "Démonstration — événement fictif pour tests manuels").ToListAsync();
                foreach (var entry in events)
                    entry.CreatedAt = entry.Action == AuditAction.CreateAccount ? user.CreatedAt : user.CreatedAt.AddDays(1).AddHours((int)entry.Action);
                var activeDates = (await db.AccountActivityDays.Where(a => a.UserId == id).Select(a => a.Date).ToListAsync()).ToHashSet();
                for (var day = 1; day < Math.Min(age, 180); day++)
                    if ((day * 7 + i * 3) % (3 + i % 5) == 0 && activeDates.Add(today.AddDays(-day)))
                        db.AccountActivityDays.Add(new() { UserId = id, Date = today.AddDays(-day) });
                if (i > 12) continue;
                var nights = await db.SleepEntries.Where(e => e.UserId == id).ToListAsync();
                foreach (var night in nights.Where(n => n.Notes == "Démonstration — nuit fictive" || n.Notes == "Démonstration — historique fictif"))
                {
                    // Nuit suivie et moment de saisie sont deux dates distinctes : saisies le lendemain ou avec retard.
                    var recorded = night.Date.AddDays(night.Date.DayNumber % 4).ToDateTime(new TimeOnly(9 + i % 9, i % 4 * 15), DateTimeKind.Utc);
                    night.CreatedAt = recorded < now ? recorded : now.AddMinutes(-i);
                }
                var dates = nights.Select(n => n.Date).ToHashSet();
                var habits = (await db.HabitEntries.Where(h => h.UserId == id).Select(h => h.Date).ToListAsync()).ToHashSet();
                for (var day = 1; day <= 180; day++)
                {
                    if ((day + i) % 11 == 0) continue; // Quelques jours sans saisie, comme en utilisation réelle.
                    var date = today.AddDays(-day);
                    var rhythm = (int)Math.Round(2 * Math.Sin(day / 12.0 + i));
                    if (dates.Add(date)) db.SleepEntries.Add(new()
                    {
                        UserId = id, Date = date, RecordedTimeZoneId = user.Timezone ?? "UTC", Bedtime = new(22 + (day + i) % 2, day % 4 * 15),
                        WakeTime = new(6 + (day / 9 + i) % 3, day % 3 * 15), SleepOnsetMinutes = 10 + (day + i) % 5 * 5,
                        Awakenings = (day + i) % 4, QualityRating = Math.Clamp(7 + rhythm, 1, 10), RefreshmentRating = Math.Clamp(6 + rhythm, 1, 10),
                        Notes = "Démonstration — historique fictif",
                        CreatedAt = date.AddDays(day % 3).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc) < now
                            ? date.AddDays(day % 3).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc) : now.AddMinutes(-i)
                    });
                    if (habits.Add(date)) db.HabitEntries.Add(new()
                    {
                        UserId = id, Date = date, RecordedTimeZoneId = user.Timezone ?? "UTC", CaffeineLastTime = new(12 + day % 6, 0), AlcoholDrinks = day % 8 == 0 ? 1 : 0,
                        ScreenMinutesBeforeBed = (day + i) % 6 * 15, ExerciseMinutes = day % 5 * 15,
                        StressLevel = Math.Clamp(5 - rhythm, 1, 10), NapMinutes = day % 7 == 0 ? 25 : 0, Notes = "Démonstration — historique fictif"
                    });
                }
            }
            var articles = await db.Articles.Where(a => a.Slug.StartsWith("demonstration-manuelle-78-") && a.AuthorUserId == "manual78-003" && a.Status == ArticleStatus.Published).ToListAsync();
            foreach (var article in articles)
            {
                article.PublishedAt = anchor.AddDays(-185);
                var dates = (await db.ArticleVisitDays.Where(v => v.ArticleId == article.Id).Select(v => v.Date).ToListAsync()).ToHashSet();
                for (var day = 1; day <= 180; day++)
                {
                    var date = today.AddDays(-day);
                    if (dates.Add(date)) db.ArticleVisitDays.Add(new() { ArticleId = article.Id, Date = date,
                        Views = (day * 13 + article.Id * 7) % 29 + (day % 7 is 0 or 6 ? 20 : 0) + (180 - day) / 12 });
                }
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        });
        var scores = scope.ServiceProvider.GetRequiredService<ISleepScoreService>();
        for (var i = 1; i <= 12; i++) await scores.RecalculateAllAsync($"manual78-{i:000}");
        if (!generateReports) return;
        var generator = scope.ServiceProvider.GetRequiredService<IReportGenerator>();
        for (var month = 0; month < 6; month++)
            for (var slot = 0; slot <= month % 4; slot++)
            {
                var end = today.AddDays(-1 - month * 27 - slot * 3);
                var start = end.AddDays(-6);
                if (await db.Reports.AnyAsync(r => r.UserId == "manual78-001" && r.DateRangeStart == start && r.DateRangeEnd == end)) continue;
                var report = new Report { UserId = "manual78-001", DateRangeStart = start, DateRangeEnd = end,
                    CreatedAt = end.ToDateTime(new TimeOnly(23, 0), DateTimeKind.Utc) };
                db.Reports.Add(report);
                await db.SaveChangesAsync();
                var id = report.Id;
                await generator.GenerateAsync(id, "fr");
                if (!await db.Reports.AnyAsync(r => r.Id == id && r.PdfPath != null))
                    throw new InvalidOperationException("Le PDF de démonstration n'a pas pu être généré.");
            }
    }
}
