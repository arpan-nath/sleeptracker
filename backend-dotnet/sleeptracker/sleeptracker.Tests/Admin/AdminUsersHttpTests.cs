using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Enums;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
namespace sleeptracker.Tests.Admin;
public sealed class AdminUsersHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    private async Task<HttpClient> Login(string role, string culture = "fr")
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@users.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
            var user = new AppUser { UserName=email, Email=email, DateOfBirth=new(2000,1,1), Timezone="UTC",TargetSleepHours=8,Goal="Test" };
            Assert.True((await users.CreateAsync(user,"MotDePasse123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect=false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>
        { ["Input.Email"]=email, ["Input.Password"]="MotDePasse123!", ["__RequestVerificationToken"]=Token(page) }));
        Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
        return client;
    }

    [Fact]
    public async Task Retrait_de_role_revoque_la_session_administrative_existante()
    {
        using var admin=await Login("SuperAdmin");using var articleAdmin=await Login("AdminArticle");
        string id;
        using(var db=factory.NewDb()) id=await db.Users.Where(u=>u.Email!.EndsWith("@users.test") && db.UserRoles.Any(ur=>ur.UserId==u.Id && db.Roles.Any(r=>r.Id==ur.RoleId && r.Name=="AdminArticle")))
            .OrderByDescending(u=>u.LastLoginAt).Select(u=>u.Id).FirstAsync();
        Assert.Equal(HttpStatusCode.OK,(await articleAdmin.GetAsync("/Admin/Articles")).StatusCode);
        var page=await admin.GetStringAsync($"/Admin/Users/{id}");
        var response=await admin.PostAsync($"/Admin/Users/{id}/role",new FormUrlEncodedContent(new Dictionary<string,string>
        {{"role","AdminArticle"},{"assigned","false"},{"__RequestVerificationToken",Token(page)}}));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        response=await articleAdmin.GetAsync("/Admin/Articles");
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("/Identity/Account/Login",response.Headers.Location!.ToString());
        using(var db=factory.NewDb()) Assert.True(await db.AuditLogs.AnyAsync(a=>a.AffectedUserId==id && a.Action==AuditAction.ChangeAdminRole));
    }

    [Fact]
    public async Task Anonyme_ne_peut_pas_lire_les_comptes()
    {
        using var client=factory.ClientFor(null);var response=await client.GetAsync("/Admin/Users");
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("/Identity/Account/Login",response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("SuperAdmin",true)]
    [InlineData("GestionnaireAdministrateur",true)]
    [InlineData("AdminUtilisateur",true)]
    [InlineData("AdminArticle",false)]
    [InlineData("AdminMateriel",false)]
    [InlineData("User",false)]
    public async Task Acces_menu_et_antiforgery(string role,bool allowed)
    {
        using var client=await Login(role);
        Assert.Equal(allowed?HttpStatusCode.OK:HttpStatusCode.Redirect,(await client.GetAsync("/Admin/Users")).StatusCode);
        if(role!="User") Assert.Equal(allowed,(await client.GetStringAsync("/Admin")).Contains("href=\"/Admin/Users\""));
        Assert.Equal(allowed?HttpStatusCode.BadRequest:HttpStatusCode.Redirect,(await client.PostAsync("/Admin/Users/x/status",new FormUrlEncodedContent(new Dictionary<string,string>{{"suspended","true"}}))).StatusCode);
    }
    [Fact]
    public async Task Suspension_bloque_cookie_et_api_existants_puis_reactivation_autorise_connexion()
    {
        using var admin=await Login("SuperAdmin");using var user=await Login("User");
        string id,email;
        using(var db=factory.NewDb())
        {
            var target=await db.Users.OrderByDescending(u=>u.LastLoginAt).FirstAsync(u=>u.Email!.EndsWith("@users.test") && !db.UserRoles.Any(ur=>ur.UserId==u.Id && db.Roles.Any(r=>r.Id==ur.RoleId && r.Name=="SuperAdmin")));
            id=target.Id;email=target.Email!;
        }
        var page=await admin.GetStringAsync($"/Admin/Users/{id}/suspend");
        var response=await admin.PostAsync($"/Admin/Users/{id}/status",new FormUrlEncodedContent(new Dictionary<string,string>{{"suspended","true"},{"__RequestVerificationToken",Token(page)}}));
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await user.GetAsync("/Dashboard")).StatusCode);
        using var api=factory.ClientFor(id);
        var suspended=await api.GetAsync("/api/sleep-entries");
        Assert.Equal(HttpStatusCode.Forbidden,suspended.StatusCode);
        // Usager suspendu, pas admin : le client React ne doit pas l'envoyer vers /Admin (#70).
        Assert.False(suspended.Headers.Contains("X-SleepTrack-Space"));
        using(var db=factory.NewDb()) Assert.True(await db.AuditLogs.AnyAsync(a=>a.AffectedUserId==id && a.Action==AuditAction.ChangeUserStatus));
        page=await admin.GetStringAsync($"/Admin/Users/{id}");
        Assert.Equal(HttpStatusCode.Redirect,(await admin.PostAsync($"/Admin/Users/{id}/status",new FormUrlEncodedContent(new Dictionary<string,string>{{"suspended","false"},{"__RequestVerificationToken",Token(page)}}))).StatusCode);
        page=await user.GetStringAsync("/Identity/Account/Login");
        Assert.Equal(HttpStatusCode.Redirect,(await user.PostAsync("/Identity/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Input.Email",email},{"Input.Password","MotDePasse123!"},{"__RequestVerificationToken",Token(page)}}))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await user.GetAsync("/Dashboard")).StatusCode);
    }

    private static string[] PageLinks(string html) =>
        Regex.Matches(html, "href=\"([^\"]*page=[^\"]*)\"").Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToArray();

    [Fact]
    public async Task Pagination_mene_aux_pages_suivante_et_precedente_avec_la_recherche()
    {
        using var admin = await Login("AdminUtilisateur");
        var domain = $"p{Guid.NewGuid():N}.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            for (var i = 0; i < 21; i++)
            {
                var email = $"page{i:00}@{domain}";
                Assert.True((await users.CreateAsync(new AppUser { UserName=email, Email=email, DateOfBirth=new(2000,1,1), Timezone="UTC", TargetSleepHours=8, Goal="Test" }, "MotDePasse123!")).Succeeded);
            }
        }
        // Sans recherche : au moins 21 comptes, donc une page 2 (#75 : le lien menait à /AdminUsers?page=2, en 404).
        var next = Assert.Single(PageLinks(await admin.GetStringAsync("/Admin/Users")));
        Assert.Equal("/Admin/Users?page=2", next);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(next)).StatusCode);
        // Avec recherche : 21 comptes du domaine, 2 pages, la recherche est conservée dans les deux sens.
        next = Assert.Single(PageLinks(await admin.GetStringAsync($"/Admin/Users?search={domain}")));
        Assert.Equal($"/Admin/Users?search={domain}&page=2", next);
        var page2 = await admin.GetAsync(next);
        Assert.Equal(HttpStatusCode.OK, page2.StatusCode);
        var html = await page2.Content.ReadAsStringAsync();
        Assert.Contains("Page 2 sur 2", html);
        Assert.Contains($"page20@{domain}", html);
        Assert.Equal($"/Admin/Users?search={domain}&page=1", Assert.Single(PageLinks(html)));
    }

    private async Task<string> NewUser(string? role = null)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var email = $"{Guid.NewGuid():N}@cible.test";
        var user = new AppUser { UserName=email, Email=email, DateOfBirth=new(2000,1,1), Timezone="UTC", TargetSleepHours=8, Goal="Test" };
        Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
        if (role is not null) Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        return user.Id;
    }
    private async Task<bool> HasRole(string id, string role)
    {
        using var db = factory.NewDb();
        return await db.UserRoles.AnyAsync(ur => ur.UserId == id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role));
    }

    [Fact]
    public async Task Modification_de_son_role_exige_confirmation_et_revoque_seulement_les_autres_sessions()
    {
        using var admin = await Login("SuperAdmin");
        string id, email;
        using (var db = factory.NewDb())
        {
            var user = await db.Users.Where(u => u.Email!.EndsWith("@users.test"))
                .OrderByDescending(u => u.LastLoginAt).FirstAsync();
            id = user.Id;
            email = user.Email!;
        }
        const string role = "AdminMateriel";
        var details = $"/Admin/Users/{id}";
        var confirmUrl = $"{details}/role/{role}";
        using var anotherSession = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var loginPage = await anotherSession.GetStringAsync("/Identity/Account/Login");
        using var secondLogin = await anotherSession.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = "MotDePasse123!",
            ["__RequestVerificationToken"] = Token(loginPage)
        }));
        Assert.Equal(HttpStatusCode.Redirect, secondLogin.StatusCode);
        var page = await admin.GetStringAsync(details);
        Assert.Contains($"href=\"{confirmUrl}\"", page);
        var fields = new Dictionary<string, string>
        {
            ["role"] = role,
            ["assigned"] = "true",
            ["__RequestVerificationToken"] = Token(page)
        };
        using var unconfirmed = await admin.PostAsync($"{details}/role", new FormUrlEncodedContent(fields));
        Assert.Equal(confirmUrl, unconfirmed.Headers.Location?.ToString());
        Assert.False(await HasRole(id, role));

        page = await admin.GetStringAsync(confirmUrl);
        Assert.Contains("Vous resterez connecté ici.", WebUtility.HtmlDecode(page));
        fields["confirmation"] = WebUtility.HtmlDecode(
            Regex.Match(page, "name=\"confirmation\" value=\"([^\"]+)\"").Groups[1].Value);
        fields["__RequestVerificationToken"] = Token(page);
        using var saved = await admin.PostAsync($"{details}/role", new FormUrlEncodedContent(fields));
        Assert.Equal(details, saved.Headers.Location?.ToString());
        Assert.True(await HasRole(id, role));

        using var challenge = await anotherSession.GetAsync(details);
        Assert.Contains("/Identity/Account/Login?ReturnUrl=", challenge.Headers.Location!.ToString());
        var updated = WebUtility.HtmlDecode(await admin.GetStringAsync(details));
        Assert.Contains($"{confirmUrl}?assigned=false", updated);
        Assert.Contains("Compte mis à jour. Le changement a été journalisé.", updated);
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("GestionnaireAdministrateur")]
    public async Task Role_privilegie_exige_une_page_de_confirmation(string role)
    {
        using var admin = await Login("SuperAdmin");
        var id = await NewUser("User");
        var details = await admin.GetStringAsync($"/Admin/Users/{id}");
        // La fiche propose un lien vers la confirmation, pas un POST direct (#74).
        Assert.Contains($"href=\"/Admin/Users/{id}/role/{role}\"", details);
        Assert.Contains("Confirmation requise", details);
        Assert.DoesNotContain($"name=\"role\" value=\"{role}\"", details);

        // Une requête directe sans confirmation n'attribue rien et renvoie vers la confirmation.
        var direct = await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(new Dictionary<string,string>
            {{"role",role},{"assigned","true"},{"__RequestVerificationToken",Token(details)}}));
        Assert.Equal(HttpStatusCode.Redirect, direct.StatusCode);
        Assert.Equal($"/Admin/Users/{id}/role/{role}", direct.Headers.Location!.ToString());
        Assert.False(await HasRole(id, role));

        var confirm = await admin.GetStringAsync($"/Admin/Users/{id}/role/{role}");
        Assert.Contains("Ce compte conservera l’accès à l’espace usager", WebUtility.HtmlDecode(confirm));
        var confirmation = WebUtility.HtmlDecode(Regex.Match(confirm, "name=\"confirmation\" value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(confirmation);
        var done = await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(new Dictionary<string,string>
            {{"role",role},{"assigned","true"},{"confirmation",confirmation},{"__RequestVerificationToken",Token(confirm)}}));
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        Assert.Equal($"/Admin/Users/{id}", done.Headers.Location!.ToString());
        Assert.True(await HasRole(id, role));
        Assert.True(await HasRole(id, "User"));
        // Rôle déjà attribué : la confirmation n'a plus lieu d'être.
        Assert.Equal(HttpStatusCode.Redirect, (await admin.GetAsync($"/Admin/Users/{id}/role/{role}")).StatusCode);
    }

    [Fact]
    public async Task Role_specialise_reste_immediat_et_gestionnaire_ne_peut_pas_confirmer_superadmin()
    {
        using var manager = await Login("GestionnaireAdministrateur");
        var id = await NewUser();
        var details = await manager.GetStringAsync($"/Admin/Users/{id}");
        Assert.DoesNotContain("/role/SuperAdmin", details);
        var response = await manager.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(new Dictionary<string,string>
            {{"role","AdminArticle"},{"assigned","true"},{"__RequestVerificationToken",Token(details)}}));
        Assert.Equal($"/Admin/Users/{id}", response.Headers.Location!.ToString());
        Assert.True(await HasRole(id, "AdminArticle"));
        var forced = await manager.GetAsync($"/Admin/Users/{id}/role/SuperAdmin");
        Assert.Equal(HttpStatusCode.Redirect, forced.StatusCode);
        Assert.Equal($"/Admin/Users/{id}", forced.Headers.Location!.ToString());
        Assert.False(await HasRole(id, "SuperAdmin"));
    }

    [Fact]
    public async Task Liste_dense_en_tableau_avec_pastilles()
    {
        using var admin = await Login("AdminUtilisateur");
        var html = await admin.GetStringAsync("/Admin/Users");
        Assert.Contains("<table class=\"st-admin__table\"", html);
        Assert.Contains("<th role=\"columnheader\" scope=\"col\">Courriel</th>", html);
        Assert.Contains("st-chip st-chip--ok", html);
    }

    [Fact]
    public async Task Confirmation_ne_se_contourne_ni_par_la_casse_ni_par_un_autre_jeton()
    {
        using var admin = await Login("SuperAdmin");
        var id = await NewUser();
        var details = await admin.GetStringAsync($"/Admin/Users/{id}");
        async Task<HttpResponseMessage> Post(string role, string? confirmation)
        {
            var form = new Dictionary<string,string> {{"role",role},{"assigned","true"},{"__RequestVerificationToken",Token(details)}};
            if (confirmation is not null) form["confirmation"] = confirmation;
            return await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(form));
        }
        // Casse différente : même confirmation exigée, nom canonique dans la redirection.
        var lower = await Post("superadmin", null);
        Assert.Equal($"/Admin/Users/{id}/role/SuperAdmin", lower.Headers.Location!.ToString());
        Assert.Equal($"/Admin/Users/{id}/role/SuperAdmin", (await Post("SuperAdmin", "faux-jeton")).Headers.Location!.ToString());
        // Jeton refusé : la nouvelle confirmation explique pourquoi il faut confirmer de nouveau.
        Assert.Contains("Cette confirmation a expiré", WebUtility.HtmlDecode(await admin.GetStringAsync($"/Admin/Users/{id}/role/SuperAdmin")));
        Assert.DoesNotContain("Cette confirmation a expiré", WebUtility.HtmlDecode(await admin.GetStringAsync($"/Admin/Users/{id}/role/SuperAdmin")));
        // Jeton émis pour un autre rôle : refusé.
        var other = await admin.GetStringAsync($"/Admin/Users/{id}/role/GestionnaireAdministrateur");
        var otherToken = WebUtility.HtmlDecode(Regex.Match(other, "name=\"confirmation\" value=\"([^\"]+)\"").Groups[1].Value);
        Assert.Equal($"/Admin/Users/{id}/role/SuperAdmin", (await Post("SuperAdmin", otherToken)).Headers.Location!.ToString());
        Assert.False(await HasRole(id, "SuperAdmin"));
    }

    [Fact]
    public async Task Gardes_du_service_appliquees_au_nom_canonique_du_role()
    {
        using var admin = await Login("SuperAdmin");
        string selfId; using (var db = factory.NewDb())
            selfId = await db.Users.Where(u => u.Email!.EndsWith("@users.test") && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == "SuperAdmin")))
                .OrderByDescending(u => u.LastLoginAt).Select(u => u.Id).FirstAsync();
        var page = await admin.GetStringAsync($"/Admin/Users/{selfId}");
        // Un SuperAdmin ne retire pas son propre rôle, même écrit « superadmin ».
        var self = await admin.PostAsync($"/Admin/Users/{selfId}/role", new FormUrlEncodedContent(new Dictionary<string,string>
            {{"role","superadmin"},{"assigned","false"},{"__RequestVerificationToken",Token(page)}}));
        Assert.Contains("AccessDenied", self.Headers.Location!.ToString()); // Forbid() avec le cookie Identity
        Assert.True(await HasRole(selfId, "SuperAdmin"));
        // Redacteur ne s'attribue pas à la main, même écrit « redacteur ».
        var id = await NewUser();
        page = await admin.GetStringAsync($"/Admin/Users/{id}");
        using (var scope = factory.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync("Redacteur")) Assert.True((await roles.CreateAsync(new("Redacteur"))).Succeeded);
        }
        var writer = await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(new Dictionary<string,string>
            {{"role","redacteur"},{"assigned","true"},{"__RequestVerificationToken",Token(page)}}));
        Assert.Contains("AccessDenied", writer.Headers.Location!.ToString()); // Forbid() avec le cookie Identity
        Assert.False(await HasRole(id, "Redacteur"));
    }

    [Fact]
    public async Task Jeton_de_confirmation_perime_des_que_le_compte_change()
    {
        using var admin = await Login("SuperAdmin");
        var id = await NewUser();
        static string TokenOf(string html) => WebUtility.HtmlDecode(Regex.Match(html, "name=\"confirmation\" value=\"([^\"]+)\"").Groups[1].Value);
        var confirm = await admin.GetStringAsync($"/Admin/Users/{id}/role/SuperAdmin");
        var form = new Dictionary<string,string> {{"role","SuperAdmin"},{"assigned","true"},{"confirmation",TokenOf(confirm)},{"__RequestVerificationToken",Token(confirm)}};
        Assert.Equal($"/Admin/Users/{id}", (await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(form))).Headers.Location!.ToString());
        Assert.True(await HasRole(id, "SuperAdmin"));
        var details = await admin.GetStringAsync($"/Admin/Users/{id}");
        await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(new Dictionary<string,string>
            {{"role","SuperAdmin"},{"assigned","false"},{"__RequestVerificationToken",Token(details)}}));
        Assert.False(await HasRole(id, "SuperAdmin"));
        // Rejouer le formulaire initial : le compte a changé depuis la confirmation, rien n'est rétabli.
        await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(form));
        Assert.False(await HasRole(id, "SuperAdmin"));
    }

    [Theory]
    [InlineData("ſuperadmin")]   // s long : ToUpperInvariant donne SUPERADMIN
    [InlineData("ＳｕｐｅｒＡｄｍｉｎ")] // pleine chasse : égal pour une collation insensible à la largeur
    public async Task Variantes_unicode_du_nom_ne_contournent_pas_la_confirmation(string role)
    {
        using var admin = await Login("SuperAdmin");
        var id = await NewUser();
        var details = await admin.GetStringAsync($"/Admin/Users/{id}");
        var response = await admin.PostAsync($"/Admin/Users/{id}/role", new FormUrlEncodedContent(new Dictionary<string,string>
            {{"role",role},{"assigned","true"},{"__RequestVerificationToken",Token(details)}}));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await HasRole(id, "SuperAdmin"));
    }

    [Fact]
    public async Task Fiche_utilisateur_affiche_credits_rapports_et_historique_audit()
    {
        using var admin = await Login("SuperAdmin");
        using var userAdmin = await Login("AdminUtilisateur");
        var id = await NewUser();
        string email;
        using (var db = factory.NewDb())
        {
            email = (await db.Users.SingleAsync(u => u.Id == id)).Email!;
            db.CreditTransactions.AddRange(
                new CreditTransaction { UserId = id, Type = CreditTransactionType.FreeGrant, Amount = 10, Balance = 10, ReferenceId = "welcome", CreatedAt = DateTime.UtcNow.AddDays(-2) },
                new CreditTransaction { UserId = id, Type = CreditTransactionType.Purchase, Amount = 30, Balance = 40, ReferenceId = "order-42", CreatedAt = DateTime.UtcNow.AddDays(-1) });
            db.Reports.Add(new Report
            {
                UserId = id,
                DateRangeStart = new DateOnly(2026, 11, 1),
                DateRangeEnd = new DateOnly(2026, 11, 7),
                ScoresJson = "{}",
                RecommendationsJson = "{}",
                CreatedAt = DateTime.UtcNow.AddHours(-3)
            });
            db.AuditLogs.AddRange(
                new AuditLog { PerformedByUserId = null, AffectedUserId = id, Action = AuditAction.ChangeUserStatus, Category = AuditCategory.UserManagement, Details = "{\"PreviousStatus\":\"Active\",\"Status\":\"Suspended\"}", CreatedAt = DateTime.UtcNow.AddHours(-2) },
                new AuditLog { PerformedByUserId = null, AffectedUserId = id, Action = AuditAction.AssignAdminRole, Category = AuditCategory.AdminManagement, Details = "{\"Role\":\"AdminArticle\",\"Assigned\":true}", CreatedAt = DateTime.UtcNow.AddHours(-1) });
            await db.SaveChangesAsync();
        }

        var superHtml = WebUtility.HtmlDecode(await admin.GetStringAsync($"/Admin/Users/{id}"));
        Assert.Contains("40", superHtml);
        Assert.Contains("2026-11-01", superHtml);
        Assert.Contains("2026-11-07", superHtml);
        Assert.Contains($"/Admin/Audit?search={email}", superHtml);
        Assert.Contains("Attribution d’un rôle d’administration", superHtml);

        var userAdminHtml = WebUtility.HtmlDecode(await userAdmin.GetStringAsync($"/Admin/Users/{id}"));
        Assert.Contains("40", userAdminHtml);
        Assert.Contains("2026-11-01", userAdminHtml);
        Assert.Contains("Changement de statut de compte", userAdminHtml);
        Assert.DoesNotContain("Attribution d’un rôle d’administration", userAdminHtml);
    }
}
