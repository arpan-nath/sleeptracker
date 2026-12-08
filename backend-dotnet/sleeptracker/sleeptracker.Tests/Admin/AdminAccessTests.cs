using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Admin;

public sealed class AdminAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Anonyme_redirige_vers_la_connexion()
    {
        using var client = factory.ClientFor(null);
        var response = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("User", false)]
    [InlineData("Redacteur", false)]
    [InlineData("SuperAdmin", true)]
    [InlineData("GestionnaireAdministrateur", true)]
    [InlineData("AdminUtilisateur", true)]
    [InlineData("AdminMateriel", true)]
    [InlineData("AdminArticle", true)]
    public async Task Vrai_cookie_Identity_respecte_les_roles_et_le_lien_du_header(string role, bool allowed)
    {
        _ = factory.Server;
        var email = $"{role.ToLowerInvariant()}@admin.test";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
            var user = new AppUser { UserName = email, Email = email, Timezone = "America/Toronto",
                DateOfBirth = new(2000, 1, 1), TargetSleepHours = 8, Goal = "Test" };
            Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            userId = user.Id;

        }
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        var login = await client.PostAsync("/Identity/Account/Login?returnUrl=%2FTracking", new FormUrlEncodedContent(new Dictionary<string,string>
        { ["Input.Email"] = email, ["Input.Password"] = "MotDePasse123!", ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal(allowed ? "/Admin" : "/Tracking", login.Headers.Location!.ToString());
        var response = await client.GetAsync("/Admin");
        if (allowed)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            Assert.Equal(role is "SuperAdmin" or "AdminUtilisateur" or "GestionnaireAdministrateur", html.Contains("st-admin__number"));
            Assert.Contains("href=\"/Admin\"", html);
            Assert.Single(Regex.Matches(html, "<main[ >]"));
            foreach (var href in new[] { "/Dashboard", "/Tracking", "/Reports", "/Articles", "/Equipment", "/WriterApplications", "/Writer/Articles" })
                Assert.DoesNotContain($"href=\"{href}\"", html);
            foreach (var path in new[] { "/", "/Dashboard", "/Tracking", "/Tracking/Habits", "/Reports", "/Credits", "/Articles", "/Equipment", "/WriterApplications", "/Writer/Articles", "/Identity/Account/Manage", "/Identity/Account/Manage/PersonalData", "/Identity/Account/Register", "/app/" })
            {
                var denied = await client.GetAsync(path);
                Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
                // Chaque interface garde son administration : le client React renvoie vers la sienne (issue #86)
                Assert.Equal(path.StartsWith("/app") ? "/app/admin" : "/Admin", denied.Headers.Location!.ToString());
            }
            Assert.NotEqual(HttpStatusCode.Redirect, (await client.GetAsync("/app/admin")).StatusCode);
            // Retour de connexion OIDC du client React : jamais redirigé, sinon le code est perdu (boucle de connexion)
            Assert.NotEqual(HttpStatusCode.Redirect, (await client.GetAsync("/app/callback?code=test&state=test")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/Identity/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>()))).StatusCode);
            var deniedWrite = await client.PostAsync("/Credits/Checkout", new FormUrlEncodedContent(new Dictionary<string, string> { ["packageId"] = "1" }));
            Assert.Equal(HttpStatusCode.Forbidden, deniedWrite.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Identity/Account/Manage/ChangePassword")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Identity/Account/Manage/TwoFactorAuthentication")).StatusCode);
            // Le schéma de test ne fournit aucun rôle : la base doit tout de même bloquer l'API.
            using var api = factory.ClientFor(userId);
            foreach (var path in new[] { "/api/dashboard", "/api/sleep-entries", "/api/habit-entries" })
                Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsync("/api/sleep-entries", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await api.DeleteAsync("/api/sleep-entries/1")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await api.PostAsync("/hubs/score/negotiate?negotiateVersion=1", null)).StatusCode);
            // Le refus d'espace est marqué : c'est le seul 403 que le client React transforme en retour vers /Admin.
            var apiDenied = await api.GetAsync("/api/dashboard");
            Assert.Equal("admin", Assert.Single(apiDenied.Headers.GetValues("X-SleepTrack-Space")));
            // Un envoi trop volumineux reste une mutation refusée (403), pas un retour au formulaire usager.
            var limit = factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<sleeptracker.Services.Writers.WriterApplicationOptions>>().Value.MaxCvBytes + 128 * 1024;
            var oversized = await client.PostAsync("/WriterApplications", new ByteArrayContent(new byte[limit + 1]));
            Assert.Equal(HttpStatusCode.Forbidden, oversized.StatusCode);
            // La page publique de confidentialité ne propose pas « Mes données », réservé à l'espace usager.
            var privacy = await client.GetStringAsync("/Home/Privacy");
            Assert.DoesNotContain("href=\"/Identity/Account/Manage/PersonalData\"", privacy);
            Assert.DoesNotContain("st-privacy-rights", privacy);
            // Page 404 : retour vers l'administration, pas vers des pages usager.
            var notFound = await client.GetAsync("/page-qui-n-existe-pas");
            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
            var notFoundHtml = await notFound.Content.ReadAsStringAsync();
            Assert.Contains("class=\"btn btn-st\" href=\"/Admin\"", notFoundHtml);
            Assert.DoesNotContain("href=\"/Dashboard\"", notFoundHtml);
            Assert.DoesNotContain("href=\"/Articles\"", notFoundHtml);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("AccessDenied", response.Headers.Location!.ToString());
            Assert.DoesNotContain("href=\"/Admin\"", await client.GetStringAsync("/"));
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Tracking")).StatusCode);
            if (role == "Redacteur") Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Writer/Articles")).StatusCode);
            using var api = factory.ClientFor(userId);
            Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/dashboard")).StatusCode);
            Assert.Contains("href=\"/Identity/Account/Manage/PersonalData\"", await client.GetStringAsync("/Home/Privacy"));
            var notFoundHtml = await (await client.GetAsync("/page-qui-n-existe-pas")).Content.ReadAsStringAsync();
            Assert.Contains("href=\"/Dashboard\"", notFoundHtml);
            Assert.DoesNotContain("href=\"/Admin\"", notFoundHtml);
        }
    }
}
