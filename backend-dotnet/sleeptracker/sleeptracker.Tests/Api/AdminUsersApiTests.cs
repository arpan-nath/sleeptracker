using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Tests.Support;
namespace sleeptracker.Tests.Api;
public sealed class AdminUsersApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/users";
    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();
    [Theory]
    [InlineData("User")]
    [InlineData("AdminMateriel")]
    [InlineData("AdminArticle")]
    public async Task Roles_hors_section_refuses(string role)
    {
        var account = await TestAccounts.CreateAsync(factory, role);
        using var api = factory.ClientFor(account.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync($"{Url}/{account.Id}/status", new { suspended = true })).StatusCode);
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
    }
    [Fact]
    public async Task Statut_respecte_hierarchie_et_auto_protection()
    {
        var admin = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        var member = await TestAccounts.CreateAsync(factory, "User");
        var super = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var api = factory.ClientFor(admin.Id);
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsJsonAsync($"{Url}/{member.Id}/status", new { suspended = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync($"{Url}/{super.Id}/status", new { suspended = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync($"{Url}/{admin.Id}/status", new { suspended = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostAsJsonAsync($"{Url}/{member.Id}/status", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsJsonAsync($"{Url}/{member.Id}/status", new { suspended = false })).StatusCode);
    }
    [Fact]
    public async Task Confirmation_liee_a_action_acteur_compte_et_version()
    {
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        var otherAdmin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        var member = await TestAccounts.CreateAsync(factory, "User");
        var other = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(admin.Id);
        var action = new { role = "superadmin", assigned = true };
        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsJsonAsync($"{Url}/{member.Id}/role", action)).StatusCode);
        var prepared = await Json(await api.PostAsJsonAsync($"{Url}/{member.Id}/role-confirmation", action));
        var token = prepared.GetProperty("token").GetString();
        var confirmed = new { role = "SuperAdmin", assigned = true, confirmation = token };
        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsJsonAsync($"{Url}/{other.Id}/role", confirmed)).StatusCode);
        using var second = factory.ClientFor(otherAdmin.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await second.PostAsJsonAsync($"{Url}/{member.Id}/role", confirmed)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsJsonAsync($"{Url}/{member.Id}/role", new { role = "GestionnaireAdministrateur", assigned = true, confirmation = token })).StatusCode);
        using (var db = factory.NewDb()) { var u = await db.Users.SingleAsync(u => u.Id == member.Id); u.ConcurrencyStamp = Guid.NewGuid().ToString(); await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsJsonAsync($"{Url}/{member.Id}/role", confirmed)).StatusCode);
        prepared = await Json(await api.PostAsJsonAsync($"{Url}/{member.Id}/role-confirmation", action));
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsJsonAsync($"{Url}/{member.Id}/role", new { role = "SuperAdmin", assigned = true, confirmation = prepared.GetProperty("token").GetString() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync($"{Url}/{admin.Id}/role", new { role = "superadmin", assigned = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsJsonAsync($"{Url}/{other.Id}/role", new { role = "Redacteur", assigned = true })).StatusCode);
    }
    [Fact]
    public async Task Creation_compte_admin_sans_profil_et_roles_limites()
    {
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        var manager = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        using var api = factory.ClientFor(admin.Id);
        var command = new { account = new { email = $"api-{Guid.NewGuid():N}@test.local", password = "MotDePasse123!", confirmPassword = "MotDePasse123!", timezone = "", goal = "", preferredLanguage = "fr" }, roles = new[] { "AdminMateriel" } };
        using var restricted = factory.ClientFor(manager.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await restricted.PostAsJsonAsync(Url, command)).StatusCode);
        var response = await api.PostAsJsonAsync(Url, command);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var id = (await Json(response)).GetProperty("id").GetString();
        using var db = factory.NewDb();
        var stored = await db.Users.SingleAsync(u => u.Id == id);
        Assert.Null(stored.DateOfBirth); Assert.Null(stored.Goal);
        Assert.False(await db.CreditTransactions.AnyAsync(c => c.UserId == id));
    }
}
