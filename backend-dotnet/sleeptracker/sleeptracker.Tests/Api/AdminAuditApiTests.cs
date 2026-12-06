using System.Net;
using System.Text.Json;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

public sealed class AdminAuditApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/audit";
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Theory]
    [InlineData("User")]
    [InlineData("Redacteur")]
    [InlineData("AdminArticle")]
    [InlineData("AdminMateriel")]
    public async Task Roles_hors_audit_refuses(string role)
    {
        var actor = await TestAccounts.CreateAsync(factory, role);
        using var api = factory.ClientFor(actor.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync(Url + "/options")).StatusCode);
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
    }

    [Theory]
    [InlineData("SuperAdmin", true)]
    [InlineData("GestionnaireAdministrateur", true)]
    [InlineData("AdminUtilisateur", false)]
    public async Task Filtres_pagination_et_portee_des_roles(string role, bool all)
    {
        var actor = await TestAccounts.CreateAsync(factory, role);
        var writer = await TestAccounts.CreateAsync(factory, "Redacteur");
        var day = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        using (var db = factory.NewDb())
        {
            for (var i = 0; i < 24; i++)
                db.AuditLogs.Add(new AuditLog { PerformedByUserId = actor.Id, AffectedUserId = writer.Id,
                    Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, CreatedAt = day.AddHours(i) });
            db.AuditLogs.AddRange(
                new AuditLog { PerformedByUserId = writer.Id, Action = AuditAction.DeleteArticle, Category = AuditCategory.Article, CreatedAt = day },
                new AuditLog { PerformedByUserId = writer.Id, Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, CreatedAt = day.AddDays(1) });
            await db.SaveChangesAsync();
        }
        using var api = factory.ClientFor(actor.Id);
        var query = "?search=" + Uri.EscapeDataString(writer.Email!) + "&roleFilter=Redacteur&from=2026-11-30&to=2026-11-30";
        var result = await Json(await api.GetAsync(Url + query + "&importance=sensitive&action=ChangeUserStatus&page=2"));
        Assert.Equal(24, result.GetProperty("total").GetInt32());
        Assert.Equal(2, result.GetProperty("pageCount").GetInt32());
        Assert.Equal(4, result.GetProperty("entries").GetArrayLength());
        Assert.All(result.GetProperty("entries").EnumerateArray(), e => {
            Assert.Equal("sensitive", e.GetProperty("importance").GetString());
            Assert.Equal("UserManagement", e.GetProperty("category").GetString());
            Assert.NotEmpty(e.GetProperty("actionLabel").GetString()!);
        });
        var options = await Json(await api.GetAsync(Url + "/options"));
        Assert.Equal(all, options.GetProperty("canViewAllCategories").GetBoolean());
        Assert.Equal(all ? Enum.GetValues<AuditCategory>().Length : 0, options.GetProperty("categories").GetArrayLength());
        Assert.Equal(Enum.GetValues<AuditAction>().Length, options.GetProperty("actions").GetArrayLength());
        Assert.Contains(options.GetProperty("roles").EnumerateArray(), r => r.GetString() == "Redacteur");
        var restricted = await Json(await api.GetAsync(Url + query + "&category=Article&importance=deletion"));
        Assert.Equal(all ? 1 : 0, restricted.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("?from=2026-02-30", "from")]
    [InlineData("?to=invalide", "to")]
    [InlineData("?from=2026-12-02&to=2026-12-01", "to")]
    public async Task Dates_invalides_erreurs_par_champ(string query, string field)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(actor.Id);
        var response = await api.GetAsync(Url + query);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Theory]
    [InlineData("?category=999")]
    [InlineData("?action=999")]
    [InlineData("?importance=unknown")]
    public async Task Filtres_inconnus_refuses(string query)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(actor.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.GetAsync(Url + query)).StatusCode);
    }
    [Theory]
    [InlineData("fr", "Suppression")]
    [InlineData("en", "Deletion")]
    [InlineData("es", "Eliminación")]
    public async Task Libelles_des_options_dans_la_langue_du_client(string language, string deletion)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(actor.Id, language);
        var options = await Json(await api.GetAsync(Url + "/options"));
        var option = options.GetProperty("eventTypes").EnumerateArray().Single(e => e.GetProperty("value").GetString() == "deletion");
        Assert.Equal(deletion, option.GetProperty("label").GetString());
    }

}
