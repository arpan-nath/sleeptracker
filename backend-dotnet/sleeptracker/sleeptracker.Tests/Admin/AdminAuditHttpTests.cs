using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Admin;

public sealed class AdminAuditHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

    private async Task<(HttpClient Client, string UserId, string Email)> Login(string role)
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@audit-http.test";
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
        return (client, userId, email);
    }

    private async Task<(string Id, string Email)> CreateUser(string prefix)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var email = $"{prefix}-{Guid.NewGuid():N}@audit-target.test";
        var user = new AppUser { UserName = email, Email = email, DateOfBirth = new(2000, 1, 1), Timezone = "UTC", TargetSleepHours = 8, Goal = "Test" };
        Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
        return (user.Id, email);
    }

    [Fact]
    public async Task Importance_validee_et_conservee_apres_erreur_de_dates()
    {
        var (client, _, _) = await Login("SuperAdmin");
        using (client)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/Admin/Audit?importance=invalide")).StatusCode);
            var response = await client.GetAsync("/Admin/Audit?importance=sensitive&from=2026-12-05&to=2026-12-01");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Matches("<option value=\"sensitive\" selected=\"selected\">Actions? sensibles?</option>", body);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Admin/Audit?importance=deletion")).StatusCode);
        }
    }

    [Fact]
    public async Task Dates_inversees_affichent_une_erreur_sous_le_champ_de_fin()
    {
        var (client, _, _) = await Login("SuperAdmin");
        using (client)
        {
            using var response = await client.GetAsync("/Admin/Audit?from=2026-01-03&to=2026-01-02");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("La date de fin doit être égale ou postérieure à la date de début.", html);
            Assert.Matches("id=\"audit-to\"[^>]*value=\"2026-01-02\"[^>]*aria-invalid=\"true\"", html);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Admin/Audit?from=2026-01-03&to=2026-01-03")).StatusCode);
        }
    }

    [Fact]
    public async Task Anonyme_redirige_vers_connexion()
    {
        using var client = factory.ClientFor(null);
        var response = await client.GetAsync("/Admin/Audit");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("SuperAdmin", true)]
    [InlineData("GestionnaireAdministrateur", true)]
    [InlineData("AdminUtilisateur", true)]
    [InlineData("AdminArticle", false)]
    [InlineData("AdminMateriel", false)]
    [InlineData("User", false)]
    [InlineData("Redacteur", false)]
    public async Task Controle_acces_et_lien_navigation_audit(string role, bool allowed)
    {
        var (client, _, _) = await Login(role);
        using (client)
        {
            var response = await client.GetAsync("/Admin/Audit");
            Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Redirect, response.StatusCode);
            if (!allowed)
                Assert.Contains("AccessDenied", response.Headers.Location!.ToString());
            if (role is not ("User" or "Redacteur"))
            {
                var adminHtml = await client.GetStringAsync("/Admin");
                Assert.Equal(allowed, adminHtml.Contains("href=\"/Admin/Audit\""));
            }
        }
    }

    [Fact]
    public async Task Portee_par_role_AdminUtilisateur_vs_Gestionnaire_et_SuperAdmin()
    {
        var (userAdmin, userAdminId, _) = await Login("AdminUtilisateur");
        var (manager, _, _) = await Login("GestionnaireAdministrateur");
        var (superAdmin, superAdminId, _) = await Login("SuperAdmin");
        using (userAdmin) using (manager) using (superAdmin)
        {
            var (userTargetId, userTargetEmail) = await CreateUser("user-evt");
            var (adminTargetId, adminTargetEmail) = await CreateUser("admin-evt");
            using (var db = factory.NewDb())
            {
                db.AuditLogs.AddRange(
                    new AuditLog
                    {
                        PerformedByUserId = userAdminId,
                        AffectedUserId = userTargetId,
                        Action = AuditAction.ChangeUserStatus,
                        Category = AuditCategory.UserManagement,
                        Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}",
                        CreatedAt = DateTime.UtcNow.AddMinutes(-2)
                    },
                    new AuditLog
                    {
                        PerformedByUserId = superAdminId,
                        AffectedUserId = adminTargetId,
                        Action = AuditAction.AssignAdminRole,
                        Category = AuditCategory.AdminManagement,
                        Details = "{\"Role\":\"AdminArticle\",\"Assigned\":true}",
                        CreatedAt = DateTime.UtcNow.AddMinutes(-1)
                    });
                await db.SaveChangesAsync();
            }

            // AdminUtilisateur voit UserManagement, jamais AdminManagement (même en forçant ?category=AdminManagement).
            var userAdminHtml = await userAdmin.GetStringAsync($"/Admin/Audit?search={userTargetEmail}");
            Assert.Contains(userTargetEmail, userAdminHtml);
            Assert.Contains($"/Admin/Users/{userTargetId}", userAdminHtml);

            var userAdminForbiddenCat = WebUtility.HtmlDecode(await userAdmin.GetStringAsync($"/Admin/Audit?category=AdminManagement&search={adminTargetEmail}"));
            Assert.DoesNotContain($"/Admin/Users/{adminTargetId}", userAdminForbiddenCat);
            Assert.Contains("0 événements trouvés", userAdminForbiddenCat);

            var userAdminForbiddenNoSearch = await userAdmin.GetStringAsync("/Admin/Audit?category=AdminManagement");
            // Partie locale et lien : le <wbr> du tableau rendrait vide une recherche du courriel complet
            Assert.DoesNotContain(adminTargetEmail.Split('@')[0], userAdminForbiddenNoSearch);
            Assert.DoesNotContain($"/Admin/Users/{adminTargetId}", userAdminForbiddenNoSearch);

            var userAdminNoFilter = WebUtility.HtmlDecode(await userAdmin.GetStringAsync($"/Admin/Audit?search={adminTargetEmail}"));
            Assert.DoesNotContain($"/Admin/Users/{adminTargetId}", userAdminNoFilter);
            Assert.Contains("0 événements trouvés", userAdminNoFilter);

            // GestionnaireAdministrateur et SuperAdmin voient les deux catégories et peuvent filtrer.
            var managerHtml = await manager.GetStringAsync($"/Admin/Audit?category=AdminManagement&action=AssignAdminRole&search={adminTargetEmail}");
            // Lien de la ligne : le courriel seul ne serait trouvé que dans le champ de recherche
            Assert.Contains($"/Admin/Users/{adminTargetId}", managerHtml);

            var superHtml = await superAdmin.GetStringAsync($"/Admin/Audit?search={adminTargetEmail}");
            Assert.Contains($"/Admin/Users/{adminTargetId}", superHtml);
        }
    }

    [Fact]
    public async Task Pagination_audit_conserve_les_filtres_sans_404()
    {
        var (superAdmin, superAdminId, _) = await Login("SuperAdmin");
        using (superAdmin)
        {
            var (targetId, targetEmail) = await CreateUser("pager");
            using (var db = factory.NewDb())
            {
                var baseTime = DateTime.UtcNow.AddHours(-2);
                for (var i = 0; i < 21; i++)
                {
                    db.AuditLogs.Add(new AuditLog
                    {
                        PerformedByUserId = superAdminId,
                        AffectedUserId = targetId,
                        Action = AuditAction.ChangeUserStatus,
                        Category = AuditCategory.UserManagement,
                        Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}",
                        CreatedAt = baseTime.AddMinutes(i)
                    });
                }
                await db.SaveChangesAsync();
            }

            var page1 = await superAdmin.GetStringAsync($"/Admin/Audit?search={targetEmail}&category=UserManagement&action=ChangeUserStatus");
            var links = Regex.Matches(page1, "href=\"([^\"]*page=[^\"]*)\"").Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToArray();
            var next = Assert.Single(links);
            Assert.StartsWith("/Admin/Audit?", next);
            Assert.Contains("page=2", next);
            Assert.Contains($"search={targetEmail}", next);
            Assert.Contains("category=UserManagement", next);
            Assert.Contains("action=ChangeUserStatus", next);

            var page2Response = await superAdmin.GetAsync(next);
            Assert.Equal(HttpStatusCode.OK, page2Response.StatusCode);
            var page2Html = await page2Response.Content.ReadAsStringAsync();
            Assert.Contains("Page 2 sur 2", page2Html);
        }
    }

    [Fact]
    public async Task Comptes_supprimes_et_evenements_systeme_affichent_des_libelles_localises()
    {
        var (superAdmin, _, _) = await Login("SuperAdmin");
        using (superAdmin)
        {
            var (targetId, targetEmail) = await CreateUser("sys-evt");
            using (var db = factory.NewDb())
            {
                db.AuditLogs.AddRange(
                    new AuditLog
                    {
                        PerformedByUserId = null,
                        AffectedUserId = null,
                        Action = AuditAction.DeleteAccount,
                        Category = AuditCategory.UserManagement,
                        CreatedAt = DateTime.UtcNow.AddMinutes(-2)
                    },
                    new AuditLog
                    {
                        PerformedByUserId = null,
                        AffectedUserId = targetId,
                        Action = AuditAction.ChangeUserStatus,
                        Category = AuditCategory.UserManagement,
                        Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}",
                        CreatedAt = DateTime.UtcNow.AddMinutes(-1)
                    });
                await db.SaveChangesAsync();
            }

            var deleteHtml = WebUtility.HtmlDecode(await superAdmin.GetStringAsync("/Admin/Audit?action=DeleteAccount"));
            Assert.Contains("Compte supprimé", deleteHtml);

            var sysHtml = WebUtility.HtmlDecode(await superAdmin.GetStringAsync($"/Admin/Audit?search={targetEmail}"));
            Assert.Contains("Système", sysHtml);
            Assert.Contains("Actif → Suspendu", sysHtml);
        }
    }

    [Fact]
    public async Task Les_courriels_du_tableau_Razor_se_coupent_apres_l_arobase()
    {
        var (superAdmin, superAdminId, adminEmail) = await Login("SuperAdmin");
        using (superAdmin)
        {
            var (targetId, targetEmail) = await CreateUser("coupure");
            using (var db = factory.NewDb())
            {
                db.AuditLogs.Add(new AuditLog
                {
                    PerformedByUserId = superAdminId,
                    AffectedUserId = targetId,
                    Action = AuditAction.ChangeUserStatus,
                    Category = AuditCategory.UserManagement,
                    Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}",
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }
            var html = await superAdmin.GetStringAsync($"/Admin/Audit?search={targetEmail}");
            var (local, domain) = (targetEmail.Split('@')[0], targetEmail.Split('@')[1]);
            Assert.Contains($">{local}@<wbr>{domain}</a>", html);
            Assert.Contains($">{adminEmail.Split('@')[0]}@<wbr>{adminEmail.Split('@')[1]}</a>", html);
        }
    }

    [Fact]
    public async Task L_historique_Razor_d_un_compte_utilise_le_tableau_d_audit_responsive()
    {
        var (superAdmin, superAdminId, adminEmail) = await Login("SuperAdmin");
        using (superAdmin)
        {
            var (targetId, _) = await CreateUser("historique");
            using (var db = factory.NewDb())
            {
                db.AuditLogs.Add(new AuditLog
                {
                    PerformedByUserId = superAdminId,
                    AffectedUserId = targetId,
                    Action = AuditAction.ChangeUserStatus,
                    Category = AuditCategory.UserManagement,
                    Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}",
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }
            var html = await superAdmin.GetStringAsync($"/Admin/Users/{targetId}");
            Assert.Contains("class=\"st-admin__table st-audit__table st-audit__table--account\"", html);
            Assert.Contains($">{adminEmail.Replace("@", "@<wbr>")}</a>", html);
        }
    }
}
