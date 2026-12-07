using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Admin;

public sealed class AdminOverviewHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

    private async Task<(HttpClient Client, string UserId)> Login(string role)
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@overview.test";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
            var user = new AppUser { UserName = email, Email = email, DateOfBirth = new(2000, 1, 1), Timezone = "UTC", TargetSleepHours = 8, Goal = "Test" };
            Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            userId = user.Id;
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = "MotDePasse123!",
            ["__RequestVerificationToken"] = Token(page)
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, userId);
    }

    [Fact]
    public async Task Modes_et_reference_sont_explicitement_affiches_et_valides()
    {
        var (client, _) = await Login("SuperAdmin");
        using (client)
        {
            var custom = WebUtility.HtmlDecode(await client.GetStringAsync("/Admin?from=2026-01-01&to=2026-01-10&comparisonMode=Custom&referenceFrom=2026-02-01&referenceTo=2026-02-05"));
            Assert.Contains("Période analysée", custom); Assert.Contains("Période de référence", custom);
            Assert.Contains("durées différentes", custom);
            Assert.Contains("data-reference-from=\"2026-02-01\"", custom);
            var none = WebUtility.HtmlDecode(await client.GetStringAsync("/Admin?from=2026-01-01&to=2026-01-10&comparisonMode=None"));
            Assert.Contains("Comparaison désactivée", none);
            Assert.DoesNotContain("<table class=\"st-stats__table\">\n                    <caption class=\"visually-hidden\">Comparaison", none);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/Admin?comparisonMode=Custom")).StatusCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/Admin?comparisonMode=Inconnu")).StatusCode);
        }
    }

    [Fact]
    public async Task Dates_inversees_reaffichent_le_formulaire_et_les_dates_saisies()
    {
        var (client, _) = await Login("SuperAdmin");
        using (client)
        {
            const string filters = "from=2026-01-03&to=2026-01-02&period=Day";
            using var response = await client.GetAsync($"/Admin?{filters}");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("La date de fin doit être égale ou postérieure à la date de début.", html);
            Assert.Contains("value=\"2026-01-03\"", html);
            Assert.Matches("id=\"stats-to\"[^>]*value=\"2026-01-02\"[^>]*aria-invalid=\"true\"", html);
            Assert.DoesNotContain("data-st-stats-chart", html);

            var corrected = await client.GetStringAsync("/Admin?from=2026-01-03&to=2026-01-03&period=Day");
            Assert.Contains("data-st-stats-chart", corrected);
            Assert.DoesNotContain("aria-invalid=\"true\"", corrected);
        }
    }

    [Fact]
    public async Task Vue_ensemble_affiche_les_sections_selon_le_role_sans_fuite()
    {
        var (superAdmin, superAdminId) = await Login("SuperAdmin");
        var (userAdmin, _) = await Login("AdminUtilisateur");
        var (articleAdmin, _) = await Login("AdminArticle");
        var (equipmentAdmin, _) = await Login("AdminMateriel");
        using (superAdmin) using (userAdmin) using (articleAdmin) using (equipmentAdmin)
        {
            var secretTargetEmail = $"secret-role-{Guid.NewGuid():N}@overview.test";
            using (var scope = factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
                var target = new AppUser { UserName = secretTargetEmail, Email = secretTargetEmail, DateOfBirth = new(2000, 1, 1), Timezone = "UTC", TargetSleepHours = 8, Goal = "Test" };
                Assert.True((await users.CreateAsync(target, "MotDePasse123!")).Succeeded);
                using var db = factory.NewDb();
                db.AuditLogs.Add(new AuditLog
                {
                    PerformedByUserId = superAdminId,
                    AffectedUserId = target.Id,
                    Action = AuditAction.AssignAdminRole,
                    Category = AuditCategory.AdminManagement,
                    Details = "{\"Role\":\"AdminArticle\",\"Assigned\":true}",
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }

            // SuperAdmin voit les files opérationnelles et l'activité récente (incluant AdminManagement).
            var superHtml = await superAdmin.GetStringAsync("/Admin");
            Assert.Contains("st-admin__quick", superHtml);
            Assert.Contains("href=\"/Admin/Articles?state=Submitted\"", superHtml);
            Assert.Contains("href=\"/Admin/WriterApplications?status=Pending\"", superHtml);
            Assert.Equal(System.Net.HttpStatusCode.OK, (await superAdmin.GetAsync("/Admin/Articles?state=Submitted")).StatusCode);
            Assert.Equal(System.Net.HttpStatusCode.OK, (await superAdmin.GetAsync("/Admin/WriterApplications?status=Pending")).StatusCode);
            Assert.Contains("href=\"/Admin/Audit\"", superHtml);
            // Le tableau insère un point de coupure <wbr> après l'arobase (lisibilité des courriels)
            Assert.Contains(secretTargetEmail.Replace("@", "@<wbr>"), superHtml);

            // AdminUtilisateur voit le lien vers /Admin/Audit mais JAMAIS l'événement AdminManagement sur /Admin.
            var userAdminHtml = await userAdmin.GetStringAsync("/Admin");
            Assert.Contains("href=\"/Admin/Audit\"", userAdminHtml);
            // Partie locale seulement : le <wbr> après l'arobase rendrait vide une recherche du courriel complet
            var secretLocalPart = secretTargetEmail.Split('@')[0];
            Assert.DoesNotContain(secretLocalPart, userAdminHtml);
            Assert.DoesNotContain("href=\"/Admin/Articles\"", userAdminHtml);
            Assert.DoesNotContain("href=\"/Admin/Equipment\"", userAdminHtml);

            // AdminArticle voit sa file d'articles, mais ni les utilisateurs, ni le matériel, ni l'audit.
            var articleHtml = await articleAdmin.GetStringAsync("/Admin");
            Assert.Contains("href=\"/Admin/Articles\"", articleHtml);
            Assert.DoesNotContain("href=\"/Admin/Users\"", articleHtml);
            Assert.DoesNotContain("href=\"/Admin/Equipment\"", articleHtml);
            Assert.DoesNotContain("href=\"/Admin/Audit\"", articleHtml);
            Assert.DoesNotContain(secretLocalPart, articleHtml);

            // AdminMateriel voit le matériel, mais ni les utilisateurs, ni les articles, ni l'audit.
            var equipHtml = await equipmentAdmin.GetStringAsync("/Admin");
            Assert.Contains("href=\"/Admin/Equipment\"", equipHtml);
            Assert.DoesNotContain("href=\"/Admin/Users\"", equipHtml);
            Assert.DoesNotContain("href=\"/Admin/Articles\"", equipHtml);
            Assert.DoesNotContain("href=\"/Admin/Audit\"", equipHtml);
            Assert.DoesNotContain(secretLocalPart, equipHtml);
        }
    }
}
