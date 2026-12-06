using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Support;
using sleeptracker.Tests.Writers;

namespace sleeptracker.Tests.Api;

public sealed class AdminWriterApplicationsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/writer-applications";
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    private async Task<int> Pending(string userId)
    {
        using var db = factory.NewDb();
        var application = new WriterApplication { UserId = userId, Motivation = "Motivation privée", CvContent = WriterApplicationServiceTests.Pdf(), SubmittedAt = DateTime.UtcNow };
        db.WriterApplications.Add(application);
        await db.SaveChangesAsync();
        return application.Id;
    }

    [Theory]
    [InlineData("User")]
    [InlineData("Redacteur")]
    [InlineData("AdminArticle")]
    [InlineData("AdminMateriel")]
    [InlineData("GestionnaireAdministrateur")]
    public async Task Section_et_CV_refuses_aux_autres_roles(string role)
    {
        var actor = await TestAccounts.CreateAsync(factory, role);
        using var api = factory.ClientFor(actor.Id);
        foreach (var path in new[] { "", "/1", "/1/cv" })
            Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync(Url + path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync(Url + "/1/decision", new { accepted = true })).StatusCode);
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
    }

    [Theory]
    [InlineData("AdminUtilisateur")]
    [InlineData("SuperAdmin")]
    public async Task Acceptation_accorde_role_supprime_CV_et_audite_une_seule_fois(string role)
    {
        var reviewer = await TestAccounts.CreateAsync(factory, role);
        var member = await TestAccounts.CreateAsync(factory, "User");
        await TestAccounts.CreateAsync(factory, "Redacteur"); // Le rôle existe comme dans le seed de l'application.
        var id = await Pending(member.Id);
        using var api = factory.ClientFor(reviewer.Id);
        var cv = await api.GetAsync($"{Url}/{id}/cv");
        Assert.Equal(HttpStatusCode.OK, cv.StatusCode);
        Assert.Equal("application/pdf", cv.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", cv.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("sandbox", cv.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", cv.Headers.CacheControl!.ToString());
        var detail = await Json(await api.GetAsync($"{Url}/{id}"));
        Assert.False(detail.GetProperty("self").GetBoolean());
        Assert.False(detail.GetProperty("application").TryGetProperty("cvContent", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync($"{Url}/{id}/decision", new { reason = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsJsonAsync($"{Url}/{id}/decision", new { accepted = true })).StatusCode);
        var again = await Json(await api.PostAsJsonAsync($"{Url}/{id}/decision", new { accepted = false, reason = "Trop tard" }));
        Assert.True(again.GetProperty("alreadyDecided").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"{Url}/{id}/cv")).StatusCode);
        using var db = factory.NewDb();
        var stored = await db.WriterApplications.SingleAsync(a => a.Id == id);
        Assert.Equal(WriterApplicationStatus.Accepted, stored.Status);
        Assert.Null(stored.CvContent);
        Assert.True(await db.UserRoles.AnyAsync(ur => ur.UserId == member.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == "Redacteur")));
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.AffectedUserId == member.Id && a.Action == AuditAction.ReviewWriterApplication));
    }

    [Fact]
    public async Task Refus_motive_auto_decision_interdite_et_compte_suspendu()
    {
        var reviewer = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        var own = await Pending(reviewer.Id);
        using var api = factory.ClientFor(reviewer.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync($"{Url}/{own}/decision", new { accepted = true })).StatusCode);
        var member = await TestAccounts.CreateAsync(factory, "User");
        var id = await Pending(member.Id);
        var invalid = await api.PostAsJsonAsync($"{Url}/{id}/decision", new { accepted = false, reason = "" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.True((await Json(invalid)).GetProperty("errors").TryGetProperty("reason", out _));
        using (var db = factory.NewDb()) {
            var user = await db.Users.SingleAsync(u => u.Id == member.Id);
            user.Status = AccountStatus.Suspended;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await api.PostAsJsonAsync($"{Url}/{id}/decision", new { accepted = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsJsonAsync($"{Url}/{id}/decision", new { accepted = false, reason = "Expérience à préciser" })).StatusCode);
        using var storedDb = factory.NewDb();
        var stored = await storedDb.WriterApplications.SingleAsync(a => a.Id == id);
        Assert.Equal("Expérience à préciser", stored.RejectionReason);
        Assert.Null(stored.CvContent);
    }

    [Fact]
    public async Task Liste_filtree_paginee_et_rang_sans_CV()
    {
        var reviewer = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        var member = await TestAccounts.CreateAsync(factory, "User");
        using (var db = factory.NewDb()) {
            for (var i = 0; i < 21; i++)
                db.WriterApplications.Add(new WriterApplication { UserId = member.Id, Motivation = "Ancienne candidature",
                    Status = WriterApplicationStatus.Rejected, SubmittedAt = new DateTime(2026, 10, 1).AddDays(i) });
            await db.SaveChangesAsync();
        }
        using var api = factory.ClientFor(reviewer.Id);
        var result = await Json(await api.GetAsync(Url + "?search=" + Uri.EscapeDataString(member.Email!) + "&status=Rejected&page=2"));
        Assert.Equal(2, result.GetProperty("pageCount").GetInt32());
        Assert.Single(result.GetProperty("applications").EnumerateArray());
        var first = result.GetProperty("applications")[0];
        Assert.Equal(1, first.GetProperty("rank").GetInt32());
        Assert.False(first.TryGetProperty("cvContent", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await api.GetAsync(Url + "?status=999")).StatusCode);
    }
}
