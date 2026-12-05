using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;
using UglyToad.PdfPig.Writer;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Core;

namespace sleeptracker.Data.Seed;

/// <summary>Candidatures fictives explicites : réexécution sans remettre à zéro les décisions manuelles.</summary>
public static class ManualWriterApplications
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        if (!provider.GetRequiredService<IHostEnvironment>().IsDevelopment())
            throw new InvalidOperationException("Candidatures fictives interdites hors développement.");
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var users = provider.GetRequiredService<UserManager<AppUser>>();
        var now = provider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var reviewer = await (from user in db.Users
            join role in db.UserRoles on user.Id equals role.UserId
            join definition in db.Roles on role.RoleId equals definition.Id
            where definition.Name == "SuperAdmin" && user.Status == AccountStatus.Active
            orderby user.Id select user.Id).FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Un SuperAdmin actif est requis pour les décisions fictives.");
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            for (var i = 1; i <= 60; i++)
            {
                var id = $"manual-writers85-{i:000}";
                var email = $"candidature-{i:000}@sleeptracker.example";
                // Ne jamais toucher un compte existant, même s'il a été modifié pendant un test.
                if (await db.Users.AnyAsync(u => u.Id == id || u.NormalizedEmail == email.ToUpperInvariant())) continue;
                var status = i <= 24 ? WriterApplicationStatus.Pending : i <= 48 ? WriterApplicationStatus.Rejected : WriterApplicationStatus.Accepted;
                var submitted = now.Date.AddDays(-(1 + (i * 7) % 90)).AddHours(8 + i % 12).AddMinutes(i % 4 * 15);
                DateTime? decided = status == WriterApplicationStatus.Pending ? null : submitted.AddHours(3 + i % 9);
                var user = new AppUser { Id=id, UserName=email, Email=email, EmailConfirmed=true,
                    DateOfBirth=new(1990+i%12,1+i%12,1+i%27), Timezone="America/Toronto", TargetSleepHours=8,
                    Goal="Démonstration — candidature fictive de rédacteur", CreatedAt=submitted.AddDays(-15),
                    UpdatedAt=decided ?? submitted, Status=AccountStatus.Active };
                var result = await users.CreateAsync(user, ManualTestData.Password);
                if (!result.Succeeded) throw new InvalidOperationException("Création du candidat fictif impossible : "+string.Join(",",result.Errors.Select(e=>e.Code)));
                result = await users.AddToRolesAsync(user, status == WriterApplicationStatus.Accepted ? ["User","Redacteur"] : ["User"]);
                if (!result.Succeeded) throw new InvalidOperationException("Attribution des rôles fictifs impossible.");
                db.UserPreferences.Add(new() { UserId=id, PreferredLanguage=new[] { "fr","en","es" }[i%3] });
                db.WriterApplications.Add(new() { UserId=id, Status=status, SubmittedAt=submitted, DecidedAt=decided,
                    ReviewedByUserId=decided is null ? null : reviewer,
                    Motivation=$"Démonstration {i:000} — candidature fictive pour tester la recherche, les filtres et la pagination. Je souhaite rédiger des articles sur les habitudes de sommeil.",
                    RejectionReason=status == WriterApplicationStatus.Rejected ? new[] {
                        "Démonstration — préciser l’expérience rédactionnelle et fournir des exemples.",
                        "Démonstration — compléter les références et les sources proposées.",
                        "Démonstration — clarifier les sujets et le public visé avant une nouvelle candidature." }[i%3] : null,
                    CvContent=status == WriterApplicationStatus.Pending ? Cv(i) : null });
                db.AuditLogs.Add(new() { PerformedByUserId=id, AffectedUserId=id, Action=AuditAction.CreateAccount,
                    Category=AuditCategory.UserManagement, CreatedAt=user.CreatedAt, Details="Démonstration — compte fictif de candidature (#85)" });
                if (decided is { } date) db.AuditLogs.Add(new() { PerformedByUserId=reviewer, AffectedUserId=id,
                    Action=AuditAction.ReviewWriterApplication, Category=AuditCategory.UserManagement, CreatedAt=date,
                    Details=$"Démonstration — décision fictive de candidature : {status} (#85)" });
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });
    }

    private static byte[] Cv(int number)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(595,842);
        page.AddText($"CV FICTIF - Candidature {number:000}",18,new PdfPoint(50,780),font);
        page.AddText("Document de demonstration pour les tests manuels SleepTrack.",12,new PdfPoint(50,740),font);
        page.AddText("Aucune personne reelle. Experience : redaction de contenus pedagogiques.",12,new PdfPoint(50,710),font);
        return builder.Build();
    }
}
