using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.DTOs.Support;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Support;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Assistance;

/// <summary>Assistance (#109) : statuts, accès au fil, réponses non lues, rapport joint.</summary>
public sealed class SupportServiceTests : IDisposable
{
    private sealed class RecordingNotifier : ISupportNotifier
    {
        public List<(string UserId, int RequestId, int Unread, string Reason)> Calls { get; } = [];
        public Task SupportUpdatedAsync(string userId, int requestId, int unread, string reason, CancellationToken cancellationToken = default)
        {
            Calls.Add((userId, requestId, unread, reason));
            return Task.CompletedTask;
        }

        public List<(IReadOnlyList<string> StaffIds, int RequestId, int Open, string Reason)> StaffCalls { get; } = [];
        public Task SupportQueueUpdatedAsync(IReadOnlyList<string> staffIds, int requestId, int open, string reason,
            CancellationToken cancellationToken = default)
        {
            StaffCalls.Add((staffIds, requestId, open, reason));
            return Task.CompletedTask;
        }
    }

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly RecordingNotifier notifier = new();
    private readonly SupportService service;

    public SupportServiceTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var name in new[] { "User", "Other", "SuperAdmin", "AdminUtilisateur", "AdminArticle", "GestionnaireAdministrateur" })
        {
            var role = name == "Other" ? "User" : name;
            if (!db.Roles.Any(r => r.Id == role) && db.ChangeTracker.Entries<IdentityRole>().All(e => e.Entity.Id != role))
                db.Roles.Add(new IdentityRole { Id = role, Name = role, NormalizedName = role.ToUpperInvariant() });
            db.Users.Add(new AppUser { Id = name, UserName = name, Email = name + "@test", TargetSleepHours = 8, DateOfBirth = new(2000, 1, 1), Timezone = "UTC", Goal = "Test" });
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = name, RoleId = role });
        }
        db.SaveChanges();
        service = new SupportService(db, notifier, TimeProvider.System, NullLogger<SupportService>.Instance);
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private async Task<int> Open(string user = "User", int? reportId = null)
    {
        var (result, id) = await service.CreateAsync(user, SupportTopic.Reports, "  Mon rapport ne se télécharge pas.\r\n", reportId);
        Assert.Equal(SupportResult.Saved, result.Status);
        return id!.Value;
    }

    private int Report(string user, bool ready = true)
    {
        var report = new Report { UserId = user, DateRangeStart = new(2026, 11, 1), DateRangeEnd = new(2026, 11, 30), PdfPath = ready ? "r.pdf" : null, CreatedAt = DateTime.UtcNow };
        db.Reports.Add(report);
        db.SaveChanges();
        return report.Id;
    }

    [Fact]
    public async Task Ouverture_garde_le_message_nettoye_et_le_statut_ouvert()
    {
        var id = await Open();
        var thread = await service.GetForUserAsync("User", id);
        Assert.NotNull(thread);
        Assert.Equal(SupportRequestStatus.Open, thread.Status);
        Assert.Equal("Mon rapport ne se télécharge pas.", Assert.Single(thread.Messages).Body);
        Assert.False(thread.Messages[0].FromSupport);
    }

    [Theory]
    [InlineData(null, "texte", "Topic")]
    [InlineData((SupportTopic)42, "texte", "Topic")]
    [InlineData(SupportTopic.Other, "   ", "Body")]
    public async Task Sujet_et_message_obligatoires(SupportTopic? topic, string body, string field)
    {
        var (result, id) = await service.CreateAsync("User", topic, body, null);
        Assert.Equal(SupportResult.InvalidInput, result.Status);
        Assert.Null(id);
        Assert.Contains(result.Errors, e => e.Field == field);
        Assert.False(await db.SupportRequests.AnyAsync());
    }

    [Fact]
    public async Task Message_trop_long_refuse()
    {
        var (result, _) = await service.CreateAsync("User", SupportTopic.Other, new string('a', 2001), null);
        Assert.Equal("too_long", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task Seul_un_rapport_termine_de_l_utilisateur_peut_etre_joint()
    {
        var mine = Report("User");
        var pending = Report("User", ready: false);
        var someoneElse = Report("Other");
        foreach (var reportId in new[] { pending, someoneElse, 999 })
        {
            var (result, _) = await service.CreateAsync("User", SupportTopic.Reports, "texte", reportId);
            Assert.Contains(result.Errors, e => e.Field == "ReportId");
        }
        var id = await Open(reportId: mine);
        var thread = await service.GetForUserAsync("User", id);
        Assert.Equal(mine, thread!.Report!.Id);
        Assert.Equal([mine], (await service.GetReportOptionsAsync("User")).Select(r => r.Id));
    }

    [Fact]
    public async Task Rapport_supprime_ensuite_reste_reference_sans_details()
    {
        var reportId = Report("User");
        var id = await Open(reportId: reportId);
        await db.Reports.Where(r => r.Id == reportId).ExecuteDeleteAsync();
        var thread = await service.GetForStaffAsync("SuperAdmin", id);
        Assert.Equal(reportId, thread!.ReportId);
        Assert.Null(thread.Report);
    }

    [Fact]
    public async Task Fil_invisible_pour_un_autre_utilisateur_et_les_autres_roles()
    {
        var id = await Open();
        Assert.Null(await service.GetForUserAsync("Other", id));
        Assert.Equal(SupportResult.NotFound, (await service.ReplyAsUserAsync("Other", id, "intrus")).Status);
        Assert.Equal(SupportResult.NotFound, await service.ResolveAsUserAsync("Other", id));
        foreach (var role in new[] { "AdminArticle", "GestionnaireAdministrateur", "User" })
        {
            Assert.Null(await service.GetForStaffAsync(role, id));
            Assert.Equal(SupportResult.Forbidden, (await service.ReplyAsStaffAsync(role, id, "réponse")).Status);
            Assert.Equal(SupportResult.Forbidden, await service.ResolveAsStaffAsync(role, id));
        }
        Assert.Empty((await service.GetMineAsync("Other", 1)).Requests);
    }

    [Fact]
    public async Task Membre_du_support_suspendu_refuse()
    {
        var id = await Open();
        var staff = await db.Users.SingleAsync(u => u.Id == "AdminUtilisateur");
        staff.Status = AccountStatus.Suspended;
        await db.SaveChangesAsync();
        Assert.Equal(SupportResult.Forbidden, (await service.ReplyAsStaffAsync("AdminUtilisateur", id, "réponse")).Status);
    }

    [Fact]
    public async Task Echange_complet_statuts_non_lu_et_avis()
    {
        var id = await Open();

        Assert.Equal(SupportResult.Saved, (await service.ReplyAsStaffAsync("AdminUtilisateur", id, "Pouvez-vous réessayer ?")).Status);
        Assert.Equal(1, await service.CountUnreadAsync("User"));
        Assert.Equal(("User", id, 1, "reply"), Assert.Single(notifier.Calls));
        var listed = Assert.Single((await service.GetMineAsync("User", 1)).Requests);
        Assert.True(listed.Unread);
        Assert.Equal(SupportRequestStatus.AwaitingUser, listed.Status);

        // Ouvrir le fil vaut lecture, et le compteur des autres onglets est mis à jour
        var thread = await service.GetForUserAsync("User", id);
        Assert.Equal(0, await service.CountUnreadAsync("User"));
        Assert.Equal(("User", id, 0, "read"), notifier.Calls[^1]);
        Assert.True(thread!.Messages[^1].FromSupport);
        Assert.Null(thread.Messages[^1].StaffEmail);

        Assert.Equal(SupportResult.Saved, (await service.ReplyAsUserAsync("User", id, "Toujours bloqué.")).Status);
        Assert.Equal(SupportRequestStatus.Open, (await service.GetForStaffAsync("SuperAdmin", id))!.Status);

        Assert.Equal(SupportResult.Saved, await service.ResolveAsStaffAsync("SuperAdmin", id));
        Assert.Equal(("User", id, 0, "resolved"), notifier.Calls[^1]);
        var resolved = await service.GetForStaffAsync("SuperAdmin", id);
        Assert.Equal(SupportRequestStatus.Resolved, resolved!.Status);
        Assert.NotNull(resolved.ResolvedAt);
        Assert.Equal("AdminUtilisateur@test", resolved.Messages[1].StaffEmail);
        Assert.Equal(3, resolved.Messages.Count);

        // Fil en lecture seule : plus de réponse, ni d'un côté ni de l'autre
        Assert.Equal(SupportResult.Resolved, (await service.ReplyAsUserAsync("User", id, "encore")).Status);
        Assert.Equal(SupportResult.Resolved, (await service.ReplyAsStaffAsync("SuperAdmin", id, "encore")).Status);
        Assert.Equal(3, await db.SupportMessages.CountAsync());
    }

    [Fact]
    public async Task Le_support_est_averti_en_direct_sauf_l_auteur_et_les_comptes_suspendus()
    {
        static string[] Sorted(IReadOnlyList<string> ids) => [.. ids.Order()];
        var both = new[] { "AdminUtilisateur", "SuperAdmin" };

        var id = await Open();
        var created = Assert.Single(notifier.StaffCalls);
        Assert.Equal((id, 1, "created"), (created.RequestId, created.Open, created.Reason));
        Assert.Equal(both, Sorted(created.StaffIds));
        Assert.Equal(1, await service.CountOpenAsync());

        // Le membre qui répond n'est pas averti de sa propre réponse ; la demande quitte la file des ouvertes
        await service.ReplyAsStaffAsync("AdminUtilisateur", id, "Réessayez.");
        var answered = notifier.StaffCalls[^1];
        Assert.Equal((id, 0, "answered"), (answered.RequestId, answered.Open, answered.Reason));
        Assert.Equal(["SuperAdmin"], Sorted(answered.StaffIds));

        await service.ReplyAsUserAsync("User", id, "Toujours bloqué.");
        var replied = notifier.StaffCalls[^1];
        Assert.Equal((id, 1, "reply"), (replied.RequestId, replied.Open, replied.Reason));
        Assert.Equal(both, Sorted(replied.StaffIds));

        // Rôles et statut relus en base : un membre suspendu ne reçoit plus rien
        var suspended = await db.Users.SingleAsync(u => u.Id == "SuperAdmin");
        suspended.Status = AccountStatus.Suspended;
        await db.SaveChangesAsync();
        await service.ResolveAsUserAsync("User", id);
        var resolved = notifier.StaffCalls[^1];
        Assert.Equal((id, 0, "resolved"), (resolved.RequestId, resolved.Open, resolved.Reason));
        Assert.Equal(["AdminUtilisateur"], Sorted(resolved.StaffIds));

        // Rien n'a changé : aucun avis
        var calls = notifier.StaffCalls.Count;
        await service.ResolveAsUserAsync("User", id);
        Assert.Equal(SupportResult.Resolved, (await service.ReplyAsUserAsync("User", id, "encore")).Status);
        Assert.Equal(calls, notifier.StaffCalls.Count);
    }

    [Fact]
    public async Task L_utilisateur_peut_resoudre_sa_demande()
    {
        var id = await Open();
        await service.ReplyAsStaffAsync("SuperAdmin", id, "Réponse");
        Assert.Equal(SupportResult.Saved, await service.ResolveAsUserAsync("User", id));
        Assert.Equal(0, await service.CountUnreadAsync("User"));
        // Le compteur des autres onglets est averti que la réponse ne compte plus comme non lue
        Assert.Equal(("User", id, 0, "read"), notifier.Calls[^1]);
        var calls = notifier.Calls.Count;
        Assert.Equal(SupportResult.Saved, await service.ResolveAsUserAsync("User", id));
        Assert.Equal(calls, notifier.Calls.Count);
        Assert.Equal(SupportRequestStatus.Resolved, (await service.GetForUserAsync("User", id))!.Status);
    }

    [Fact]
    public async Task Un_membre_du_support_ne_repond_pas_a_sa_propre_demande()
    {
        var id = await Open("SuperAdmin");
        Assert.Equal(SupportResult.Forbidden, (await service.ReplyAsStaffAsync("SuperAdmin", id, "moi")).Status);
        Assert.Equal(SupportResult.Saved, (await service.ReplyAsStaffAsync("AdminUtilisateur", id, "collègue")).Status);
    }

    [Fact]
    public async Task File_du_support_par_statut_et_plus_ancienne_attente_d_abord()
    {
        var first = await Open();
        var second = await Open("Other");
        var answered = await Open();
        await service.ReplyAsStaffAsync("SuperAdmin", answered, "Réponse");
        // L'utilisateur relance la première demande : elle redevient la plus récente
        await service.ReplyAsUserAsync("User", first, "Relance");

        var open = await service.GetQueueAsync(SupportRequestStatus.Open, 1);
        Assert.Equal([second, first], open.Requests.Select(r => r.Id));
        Assert.Equal((2, 1, 0), (open.OpenCount, open.AwaitingUserCount, open.ResolvedCount));
        Assert.Equal("Other@test", open.Requests[0].Email);
        Assert.Equal([answered], (await service.GetQueueAsync(SupportRequestStatus.AwaitingUser, 1)).Requests.Select(r => r.Id));
    }

    [Fact]
    public async Task Suppression_du_compte_efface_ses_demandes()
    {
        var id = await Open();
        await service.ReplyAsStaffAsync("SuperAdmin", id, "Réponse");
        db.Users.Remove(await db.Users.SingleAsync(u => u.Id == "User"));
        await db.SaveChangesAsync();
        Assert.False(await db.SupportRequests.AnyAsync());
        Assert.False(await db.SupportMessages.AnyAsync());
    }

    [Fact]
    public async Task Apercu_tronque_les_longs_messages()
    {
        await service.CreateAsync("User", SupportTopic.Other, new string('x', 500), null);
        var preview = Assert.Single((await service.GetMineAsync("User", 1)).Requests).Preview;
        Assert.True(preview.Length <= 141);
        Assert.EndsWith("…", preview);
    }
}
