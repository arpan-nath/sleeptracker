using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Writers;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Writers;
using sleeptracker.Tests.Scoring;
namespace sleeptracker.Tests.Writers;

/// <summary>Nouvelle candidature après un refus (#65) : délai, limite, une seule candidature en attente.</summary>
public sealed class WriterReapplyTests : IDisposable
{
    private sealed class Clock : TimeProvider { public DateTimeOffset Now { get; set; } = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Now; }
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly Clock clock = new();
    private readonly WriterApplicationService service;

    public WriterReapplyTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var name in new[] { "User", "AdminUtilisateur", "Redacteur" })
        {
            db.Roles.Add(new IdentityRole { Id = name, Name = name, NormalizedName = name.ToUpperInvariant() });
            db.Users.Add(new AppUser { Id = name, UserName = name, Email = name + "@test", TargetSleepHours = 8, DateOfBirth = new(2000, 1, 1), Timezone = "UTC", Goal = "Test", SecurityStamp = "initial" });
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = name, RoleId = name });
        }
        db.SaveChanges();
        service = new(db, Options.Create(new WriterApplicationOptions { MaxCvSizeMb = 1 }), clock);
    }
    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private async Task<WriterApplicationResult> Submit(string user = "User") =>
        (await service.SubmitAsync(user, "Motivation de test", "cv.pdf", new MemoryStream(WriterApplicationServiceTests.Pdf()))).Status;
    private async Task<int> SubmitAndReject()
    {
        Assert.Equal(WriterApplicationResult.Saved, await Submit());
        var id = (await service.GetMineAsync("User"))!.Id;
        Assert.Equal(WriterApplicationResult.Saved, (await service.DecideAsync("AdminUtilisateur", id, false, "Pas encore")).Status);
        return id;
    }

    [Fact]
    public async Task Nouvelle_candidature_refusee_avant_14_jours_et_acceptee_pile_a_14_jours()
    {
        await SubmitAndReject();
        var decidedAt = clock.Now;
        clock.Now = decidedAt.AddDays(14).AddSeconds(-1);
        Assert.Equal(WriterApplicationResult.ReapplyTooSoon, await Submit());
        var eligibility = await service.GetEligibilityAsync("User");
        Assert.Equal(decidedAt.AddDays(14).UtcDateTime, eligibility.ReapplyAt);
        Assert.Equal(WriterApplicationResult.ReapplyTooSoon, eligibility.Blocker);
        Assert.Equal(4, eligibility.Remaining);

        clock.Now = decidedAt.AddDays(14);
        Assert.Null((await service.GetEligibilityAsync("User")).Blocker);
        Assert.Equal(WriterApplicationResult.Saved, await Submit());
        // La plus récente est renvoyée, avec son rang ; le refus précédent est conservé sans CV
        var latest = (await service.GetMineAsync("User"))!;
        Assert.Equal(WriterApplicationStatus.Pending, latest.Status);
        Assert.Equal(2, latest.Rank);
        Assert.Equal(2, await db.WriterApplications.CountAsync(a => a.UserId == "User"));
        Assert.Null((await db.WriterApplications.SingleAsync(a => a.Status == WriterApplicationStatus.Rejected)).CvContent);
    }

    [Fact]
    public async Task Sixieme_candidature_refusee_quel_que_soit_le_delai()
    {
        for (var i = 0; i < 5; i++) { await SubmitAndReject(); clock.Now = clock.Now.AddDays(30); }
        Assert.Equal(WriterApplicationResult.LimitReached, await Submit());
        var eligibility = await service.GetEligibilityAsync("User");
        Assert.Equal((5, 0, WriterApplicationResult.LimitReached), (eligibility.Count, eligibility.Remaining, eligibility.Blocker!.Value));
        clock.Now = clock.Now.AddYears(1);
        Assert.Equal(WriterApplicationResult.LimitReached, await Submit());
    }

    [Fact]
    public async Task Candidature_en_attente_redacteur_et_compte_suspendu_bloquent()
    {
        Assert.Equal(WriterApplicationResult.Saved, await Submit());
        Assert.Equal(WriterApplicationResult.AlreadySubmitted, await Submit());
        Assert.Equal(WriterApplicationResult.AlreadyWriter, await Submit("Redacteur"));
        var suspended = await db.Users.SingleAsync(u => u.Id == "AdminUtilisateur");
        suspended.Status = AccountStatus.Suspended; await db.SaveChangesAsync();
        Assert.Equal(WriterApplicationResult.Forbidden, await Submit("AdminUtilisateur"));
    }

    [Fact]
    public async Task La_base_refuse_deux_candidatures_en_attente_pour_le_meme_compte()
    {
        // Simule deux envois simultanés : les deux contrôles applicatifs passent, l'index unique filtré tranche.
        db.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "A", Status = WriterApplicationStatus.Pending, SubmittedAt = clock.Now.UtcDateTime });
        db.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "B", Status = WriterApplicationStatus.Pending, SubmittedAt = clock.Now.UtcDateTime });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        // Plusieurs candidatures décidées pour le même compte restent possibles
        db.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "C", Status = WriterApplicationStatus.Rejected, SubmittedAt = clock.Now.UtcDateTime, DecidedAt = clock.Now.UtcDateTime });
        db.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "D", Status = WriterApplicationStatus.Rejected, SubmittedAt = clock.Now.UtcDateTime, DecidedAt = clock.Now.UtcDateTime });
        db.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "E", Status = WriterApplicationStatus.Pending, SubmittedAt = clock.Now.UtcDateTime });
        await db.SaveChangesAsync();
        Assert.Equal(3, await db.WriterApplications.CountAsync());
    }

    [Fact]
    public async Task Suppression_du_compte_supprime_toutes_ses_candidatures()
    {
        await SubmitAndReject(); clock.Now = clock.Now.AddDays(14); Assert.Equal(WriterApplicationResult.Saved, await Submit());
        db.Users.Remove(await db.Users.SingleAsync(u => u.Id == "User")); await db.SaveChangesAsync();
        Assert.Equal(0, await db.WriterApplications.CountAsync());
    }

    /// <summary>Flux qui exécute une action pendant la lecture du PDF, pour simuler une décision concurrente.</summary>
    private sealed class InterruptingStream(byte[] data, Func<Task> during) : MemoryStream(data)
    {
        private bool done;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!done) { done = true; await during(); }
            return await base.ReadAsync(buffer, cancellationToken);
        }
    }

    [Fact]
    public async Task Admissibilite_relue_au_moment_de_l_insertion()
    {
        // Pendant la lecture du PDF, une autre requête enregistre une candidature refusée à l'instant (autre contexte, même base).
        var stream = new InterruptingStream(WriterApplicationServiceTests.Pdf(), async () =>
        {
            await using var other = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
            other.WriterApplications.Add(new WriterApplication { UserId = "User", Motivation = "Concurrente", Status = WriterApplicationStatus.Rejected,
                SubmittedAt = clock.Now.UtcDateTime, DecidedAt = clock.Now.UtcDateTime, RejectionReason = "Refus" });
            await other.SaveChangesAsync();
        });
        var result = await service.SubmitAsync("User", "Motivation de test", "cv.pdf", stream);
        Assert.Equal(WriterApplicationResult.ReapplyTooSoon, result.Status);
        Assert.Equal(1, await db.WriterApplications.CountAsync());
    }

    [Fact]
    public async Task Candidature_acceptee_puis_role_retire_ne_rouvre_pas_le_formulaire()
    {
        Assert.Equal(WriterApplicationResult.Saved, await Submit());
        var id = (await service.GetMineAsync("User"))!.Id;
        Assert.Equal(WriterApplicationResult.Saved, (await service.DecideAsync("AdminUtilisateur", id, true, null)).Status);
        db.UserRoles.Remove(await db.UserRoles.SingleAsync(ur => ur.UserId == "User" && ur.RoleId == "Redacteur")); await db.SaveChangesAsync();
        clock.Now = clock.Now.AddDays(60);
        Assert.False(await service.IsWriterAsync("User"));
        Assert.Equal(WriterApplicationResult.AlreadyWriter, await Submit());
        Assert.Equal(WriterApplicationResult.AlreadyWriter, (await service.GetEligibilityAsync("User")).Blocker);
    }
}
