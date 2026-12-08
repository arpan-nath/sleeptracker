using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Assistance;

/// <summary>Assistance (#109) par l'API React et les pages Razor : accès, parcours complet et erreurs.</summary>
public sealed class SupportHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task Parcours_api_utilisateur_puis_support()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        var staff = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        using var api = factory.ClientFor(user.Id);
        using var admin = factory.ClientFor(staff.Id);

        var created = await api.PostAsJsonAsync("/api/support", new { topic = "Credits", body = "Mes crédits n'apparaissent pas." });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await Json(created)).GetProperty("id").GetInt32();

        var queue = await Json(await admin.GetAsync("/api/admin/support"));
        Assert.Equal("Open", queue.GetProperty("status").GetString());
        Assert.Contains(queue.GetProperty("requests").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/admin/support/{id}/messages", new { body = "Nous vérifions." })).StatusCode);
        Assert.Equal(1, (await Json(await api.GetAsync("/api/support/unread"))).GetProperty("unread").GetInt32());

        var thread = await Json(await api.GetAsync($"/api/support/{id}"));
        Assert.Equal("AwaitingUser", thread.GetProperty("status").GetString());
        Assert.Equal("Credits", thread.GetProperty("topic").GetString());
        // L'utilisateur ne voit jamais le compte du membre du support
        Assert.All(thread.GetProperty("messages").EnumerateArray(), m => Assert.Equal(JsonValueKind.Null, m.GetProperty("staffEmail").ValueKind));
        Assert.Equal(0, (await Json(await api.GetAsync("/api/support/unread"))).GetProperty("unread").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsync($"/api/support/{id}/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsJsonAsync($"/api/support/{id}/messages", new { body = "encore" })).StatusCode);
    }

    [Fact]
    public async Task Erreurs_par_champ_et_demande_d_un_autre_introuvable()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        var other = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(user.Id);
        using var intruder = factory.ClientFor(other.Id);

        var invalid = await api.PostAsJsonAsync("/api/support", new { body = "" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        var errors = (await Json(invalid)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("topic", out _));
        Assert.True(errors.TryGetProperty("body", out _));

        var id = (await Json(await api.PostAsJsonAsync("/api/support", new { topic = "Account", body = "Question" }))).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/support/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PostAsJsonAsync($"/api/support/{id}/messages", new { body = "intrus" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PostAsync($"/api/support/{id}/resolve", null)).StatusCode);
    }

    [Fact]
    public async Task Mes_donnees_inclut_les_demandes_sans_le_compte_du_support()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        var staff = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(user.Id);
        using var admin = factory.ClientFor(staff.Id);
        var id = (await Json(await api.PostAsJsonAsync("/api/support", new { topic = "Reports", body = "Rapport vide" }))).GetProperty("id").GetInt32();
        await admin.PostAsJsonAsync($"/api/admin/support/{id}/messages", new { body = "Réponse du support" });

        var export = await api.GetAsync("/api/account/personal-data");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        var text = await export.Content.ReadAsStringAsync();
        var request = Assert.Single(JsonDocument.Parse(text).RootElement.GetProperty("supportRequests").EnumerateArray());
        Assert.Equal(2, request.GetProperty("messages").GetArrayLength());
        Assert.DoesNotContain(staff.Email!, text);
    }

    [Theory]
    [InlineData("User")]
    [InlineData("AdminArticle")]
    [InlineData("AdminMateriel")]
    [InlineData("GestionnaireAdministrateur")]
    public async Task File_du_support_refusee_aux_autres_roles(string role)
    {
        var actor = await TestAccounts.CreateAsync(factory, role);
        using var api = factory.ClientFor(actor.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync("/api/admin/support")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync("/api/admin/support/1/messages", new { body = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync("/api/admin/support/open")).StatusCode);
        // Avis en direct du support : réservés aux deux rôles, par jeton comme par cookie
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsync("/hubs/support/negotiate?negotiateVersion=1", null)).StatusCode);
        using var browser = await TestAccounts.LoginAsync(factory, actor);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/Admin/Support")).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await browser.PostAsync("/hubs/support/negotiate?negotiateVersion=1", null)).StatusCode);
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("AdminUtilisateur")]
    public async Task Pages_razor_du_support_ouvertes_aux_deux_roles(string role)
    {
        var actor = await TestAccounts.CreateAsync(factory, role);
        using var browser = await TestAccounts.LoginAsync(factory, actor);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Admin/Support")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Admin/Support?status=Resolved")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Admin/Support/999999")).StatusCode);
        // Compteur du menu d'administration et avis en direct, sans espace usager (cookie Razor et jeton React)
        Assert.Contains("data-st-support-queue-badge", await browser.GetStringAsync("/Admin/Support"));
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync("/hubs/support/negotiate?negotiateVersion=1", null)).StatusCode);
        using var api = factory.ClientFor(actor.Id);
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsync("/hubs/support/negotiate?negotiateVersion=1", null)).StatusCode);
        var open = await api.GetAsync("/api/admin/support/open");
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.True((await Json(open)).GetProperty("open").GetInt32() >= 0);
    }

    [Fact]
    public async Task Parcours_razor_ouverture_reponse_et_fil_prive()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        var other = await TestAccounts.CreateAsync(factory, "User");
        using var browser = await TestAccounts.LoginAsync(factory, user);
        using var intruder = await TestAccounts.LoginAsync(factory, other);

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Identity/Account/Manage/Support")).StatusCode);
        var form = await browser.GetStringAsync("/Identity/Account/Manage/SupportNew");
        var empty = await browser.PostAsync("/Identity/Account/Manage/SupportNew", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Topic"] = "", ["Input.Body"] = "", ["__RequestVerificationToken"] = TestAccounts.Token(form)
        }));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Contains("aria-invalid=\"true\"", await empty.Content.ReadAsStringAsync());

        var sent = await browser.PostAsync("/Identity/Account/Manage/SupportNew", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Topic"] = "Other", ["Input.Body"] = "Une question <script>alert(1)</script>", ["__RequestVerificationToken"] = TestAccounts.Token(form)
        }));
        Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);
        int id;
        using (var db = factory.NewDb())
            id = await db.SupportRequests.Where(r => r.UserId == user.Id).Select(r => r.Id).SingleAsync();

        var thread = await (await browser.GetAsync($"/Identity/Account/Manage/SupportRequest/{id}?created=true")).Content.ReadAsStringAsync();
        Assert.Contains("&lt;script&gt;", thread);
        Assert.DoesNotContain("<script>alert(1)</script>", thread);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/Identity/Account/Manage/SupportRequest/{id}")).StatusCode);

        var resolve = await browser.PostAsync($"/Identity/Account/Manage/SupportRequest/{id}?handler=Resolve", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = TestAccounts.Token(thread)
        }));
        Assert.Equal(HttpStatusCode.Redirect, resolve.StatusCode);
        using (var db = factory.NewDb())
            Assert.Equal(sleeptracker.Enums.SupportRequestStatus.Resolved, await db.SupportRequests.Where(r => r.Id == id).Select(r => r.Status).SingleAsync());
    }
}
