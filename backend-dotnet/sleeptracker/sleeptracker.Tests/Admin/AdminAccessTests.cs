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
    [InlineData("SuperAdmin", true)]
    [InlineData("GestionnaireAdministrateur", true)]
    [InlineData("AdminUtilisateur", true)]
    [InlineData("AdminMateriel", true)]
    [InlineData("AdminArticle", true)]
    public async Task Vrai_cookie_Identity_respecte_les_roles_et_le_lien_du_header(string role, bool allowed)
    {
        _ = factory.Server;
        var email = $"{role.ToLowerInvariant()}@admin.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
            var user = new AppUser { UserName = email, Email = email, Timezone = "America/Toronto",
                DateOfBirth = new(2000, 1, 1), TargetSleepHours = 8, Goal = "Test" };
            Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        }
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        var login = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string,string>
        { ["Input.Email"] = email, ["Input.Password"] = "MotDePasse123!", ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        var response = await client.GetAsync("/Admin");
        if (allowed)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            Assert.Contains("st-admin__number", html);
            Assert.Contains("href=\"/Admin\"", html);
            Assert.Single(Regex.Matches(html, "<main[ >]"));
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("AccessDenied", response.Headers.Location!.ToString());
            Assert.DoesNotContain("href=\"/Admin\"", await client.GetStringAsync("/"));
        }
    }
}
