using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services;
using sleeptracker.Services.Account;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminOptionalProfileTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static AdminAccountCreationCommand Command(params string[] roles) => new(
        new($"sans-profil-{Guid.NewGuid():N}@example.test", TestAccounts.Password, TestAccounts.Password,
            null, "", null, "", false), roles);

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("AdminUtilisateur")]
    [InlineData("AdminArticle")]
    [InlineData("AdminMateriel")]
    [InlineData("GestionnaireAdministrateur")]
    public async Task Admin_pur_est_cree_sans_profil_personnel(string role)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAdminAccountCreationService>().CreateAsync(actor.Id, Command(role));
        Assert.NotNull(result.UserId);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == result.UserId);
        Assert.Null(user.DateOfBirth); Assert.Null(user.Timezone); Assert.Null(user.TargetSleepHours); Assert.Null(user.Goal);
        Assert.False(await db.CreditTransactions.AnyAsync(t => t.UserId == user.Id));
    }

    [Theory]
    [InlineData("User")]
    [InlineData("Redacteur")]
    public async Task Profil_requis_pour_roles_personnels_meme_avec_role_admin(string role)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAdminAccountCreationService>().CreateAsync(actor.Id, Command(role, "AdminArticle"));
        Assert.Null(result.UserId);
        Assert.Contains(result.Errors, e => e.Field == "DateOfBirth");
        Assert.Contains(result.Errors, e => e.Field == "TargetSleepHours");
        Assert.Contains(result.Errors, e => e.Field == "Goal");
    }

    [Fact]
    public async Task Formulaire_admin_ignore_meme_les_champs_personnels_forges_invalides()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var client = await TestAccounts.LoginAsync(factory, actor);
        var html = await client.GetStringAsync("/Admin/Users/new");
        var email = $"admin-form-{Guid.NewGuid():N}@example.test";
        var result = await client.PostAsync("/Admin/Users/new", new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["Email"] = email, ["Password"] = TestAccounts.Password, ["ConfirmPassword"] = TestAccounts.Password,
            ["Roles"] = "AdminArticle", ["DateOfBirth"] = "pas-une-date", ["TargetSleepHours"] = "incorrect",
            ["Timezone"] = "inconnu", ["Goal"] = "Ne doit pas être conservé", ["__RequestVerificationToken"] = TestAccounts.Token(html)
        }));
        Assert.Equal(System.Net.HttpStatusCode.Redirect, result.StatusCode);
        using var scope = factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.SingleAsync(u => u.Email == email);
        Assert.Null(user.DateOfBirth); Assert.Null(user.TargetSleepHours); Assert.Null(user.Goal); Assert.Null(user.Timezone);
    }

    [Fact]
    public async Task Ajout_role_usager_a_admin_sans_profil_demande_completion_puis_autorise_dashboard()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var scope = factory.Services.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<IAdminAccountCreationService>().CreateAsync(actor.Id, Command("AdminArticle"));
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Users.SingleAsync(u => u.Id == created.UserId);
        Assert.Equal(sleeptracker.DTOs.Admin.AdminUserChangeStatus.Changed,
            await scope.ServiceProvider.GetRequiredService<IAdminUserService>().ChangeRoleAsync(actor.Id, account.Id, "User", true));
        using var client = await TestAccounts.LoginAsync(factory, account);
        var response = await client.GetAsync("/Dashboard");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/app/profile", response.Headers.Location!.ToString());
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.GetAsync("/Admin")).StatusCode);
        using var profileRedirect = await client.GetAsync("/Identity/Account/Manage");
        Assert.Equal(HttpStatusCode.Redirect, profileRedirect.StatusCode);
        Assert.EndsWith("/app/profile", profileRedirect.Headers.Location!.ToString());
        using var api = factory.ClientFor(account.Id);
        using var incomplete = await api.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, incomplete.StatusCode);
        using var problem = JsonDocument.Parse(await incomplete.Content.ReadAsStringAsync());
        Assert.Equal("profile_incomplete", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal("/app/profile", problem.RootElement.GetProperty("profileUrl").GetString());
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/account/access")).StatusCode);
        // La connexion a modifié le tampon de concurrence dans une autre requête.
        using var profileScope = factory.Services.CreateScope();
        var updated = await profileScope.ServiceProvider.GetRequiredService<IAccountService>().UpdateProfileAsync(account.Id,
            new(new(2000,1,1), "America/Toronto", 8, "Objectif personnel", "fr"));
        Assert.Equal(sleeptracker.DTOs.Account.ProfileSaveStatus.Saved, updated.Status);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Retrait_du_dernier_role_ne_donne_aucun_acces_personnel()
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        var account = await TestAccounts.CreateAsync(factory, "AdminArticle");
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IAdminUserService>();
        Assert.Equal(AdminUserChangeStatus.Changed, await users.ChangeRoleAsync(actor.Id, account.Id, "AdminArticle", false));

        using var client = await TestAccounts.LoginAsync(factory, account);
        foreach (var path in new[] { "/Dashboard", "/Tracking", "/Reports", "/Credits", "/WriterApplications",
            "/Identity/Account/Manage", "/Identity/Account/Manage/PersonalData" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Identity/Account/AccessDenied", response.Headers.Location?.ToString());
        }
        using var api = factory.ClientFor(account.Id);
        using var denied = await api.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.False(denied.Headers.Contains("X-SleepTrack-Space"));
    }
}
