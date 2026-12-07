// Réglages du compte de l'écran React (issue #86) : mot de passe, export et suppression, avec les mêmes règles que les
// pages Identity Manage/ChangePassword et Manage/PersonalData (RazorAccountPagesTests).
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

public sealed class AccountSettingsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string NewPassword = "NouveauMotDePasse456!";

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    private async Task<bool> PasswordIsAsync(string userId, string password)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        return await users.CheckPasswordAsync((await users.FindByIdAsync(userId))!, password);
    }

    [Fact]
    public async Task Changer_le_mot_de_passe_le_remplace_et_garde_la_session()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var browser = await TestAccounts.LoginAsync(factory, user, "/Dashboard");
        browser.DefaultRequestHeaders.Add(ApiFactory.UserHeader, user.Id);

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/account/password")).StatusCode);
        var changed = await browser.PutAsJsonAsync("/api/account/password", new
        {
            currentPassword = TestAccounts.Password, newPassword = NewPassword, confirmPassword = NewPassword
        });

        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.True(await PasswordIsAsync(user.Id, NewPassword));
        // « Vous restez connecté sur cet appareil » : le cookie de l'app est renouvelé, pas effacé (issue #91)
        Assert.Contains(changed.Headers.GetValues("Set-Cookie"), c =>
            c.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal)
            && !c.StartsWith(".AspNetCore.Identity.Application=;", StringComparison.Ordinal));

        // La session de l'app (cookie seul, comme au rechargement du client React) reste ouverte
        browser.DefaultRequestHeaders.Remove(ApiFactory.UserHeader);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Dashboard")).StatusCode);
    }

    [Fact]
    public async Task Messages_de_l_API_dans_la_langue_du_client_meme_avec_le_cookie_de_langue_Razor()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(user.Id, "es");
        // Le changement de mot de passe React joint le cookie de l'app (issue #91), dont la langue choisie dans Razor
        api.DefaultRequestHeaders.Add("Cookie", ".AspNetCore.Culture=c%3Dfr%7Cuic%3Dfr");

        foreach (var path in new[] { "/api/account/password", "/api/account/password/" })
        {
            var empty = await api.PutAsJsonAsync(path, new { });

            Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
            Assert.Equal("Introduzca su contraseña actual.",
                (await ProblemAsync(empty)).GetProperty("errors").GetProperty("currentPassword")[0].GetString());
        }
    }

    [Theory]
    [InlineData("de")]
    [InlineData("de, fr;q=0")]
    public async Task Sans_langue_acceptable_le_cookie_de_langue_s_applique(string acceptLanguage)
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.CreateClient(new() { AllowAutoRedirect = false });
        api.DefaultRequestHeaders.Add(ApiFactory.UserHeader, user.Id);
        api.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        api.DefaultRequestHeaders.Add("Cookie", ".AspNetCore.Culture=c%3Des%7Cuic%3Des");

        var empty = await api.PutAsJsonAsync("/api/account/password", new { });

        Assert.Equal("Introduzca su contraseña actual.",
            (await ProblemAsync(empty)).GetProperty("errors").GetProperty("currentPassword")[0].GetString());
    }

    [Fact]
    public async Task Hors_changement_de_mot_de_passe_le_cookie_de_langue_reste_prioritaire_sur_l_API()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(user.Id, "fr");
        api.DefaultRequestHeaders.Add("Cookie", ".AspNetCore.Culture=c%3Des%7Cuic%3Des");

        var deletion = await api.PostAsJsonAsync("/api/account/deletion", new { });

        Assert.Equal("Introduzca su contraseña actual.",
            (await ProblemAsync(deletion)).GetProperty("errors").GetProperty("password")[0].GetString());
    }

    [Fact]
    public async Task Mot_de_passe_refuse_avec_les_erreurs_par_champ()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(user.Id);

        var empty = await api.PutAsJsonAsync("/api/account/password", new { });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        var errors = (await ProblemAsync(empty)).GetProperty("errors");
        Assert.Equal("Saisissez votre mot de passe actuel.", errors.GetProperty("currentPassword")[0].GetString());
        Assert.True(errors.TryGetProperty("newPassword", out _));
        Assert.True(errors.TryGetProperty("confirmPassword", out _));

        var wrong = await api.PutAsJsonAsync("/api/account/password", new
        {
            currentPassword = "MauvaisMotDePasse1!", newPassword = NewPassword, confirmPassword = NewPassword
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.True((await ProblemAsync(wrong)).GetProperty("errors").TryGetProperty("currentPassword", out _));

        var mismatch = await api.PutAsJsonAsync("/api/account/password", new
        {
            currentPassword = TestAccounts.Password, newPassword = NewPassword, confirmPassword = "Autre123!"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatch.StatusCode);
        Assert.True((await ProblemAsync(mismatch)).GetProperty("errors").TryGetProperty("confirmPassword", out _));
        Assert.True(await PasswordIsAsync(user.Id, TestAccounts.Password));
    }

    [Fact]
    public async Task Export_telecharge_un_JSON_de_l_utilisateur()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(user.Id);

        var response = await api.GetAsync("/api/account/personal-data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Contains(user.Email!, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Suppression_exige_le_mot_de_passe_et_la_confirmation_puis_supprime_et_deconnecte()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var browser = await TestAccounts.LoginAsync(factory, user, "/Dashboard");
        browser.DefaultRequestHeaders.Add(ApiFactory.UserHeader, user.Id);

        var wrong = await browser.PostAsJsonAsync("/api/account/deletion", new { password = "MauvaisMotDePasse1!", confirm = true });
        var unconfirmed = await browser.PostAsJsonAsync("/api/account/deletion", new { password = TestAccounts.Password, confirm = false });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.True((await ProblemAsync(wrong)).GetProperty("errors").TryGetProperty("password", out _));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfirmed.StatusCode);
        Assert.True((await ProblemAsync(unconfirmed)).GetProperty("errors").TryGetProperty("confirm", out _));
        await using (var db = factory.NewDb())
            Assert.True(await db.Users.AnyAsync(u => u.Id == user.Id));

        var deleted = await browser.PostAsJsonAsync("/api/account/deletion", new { password = TestAccounts.Password, confirm = true });

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await using (var db = factory.NewDb())
            Assert.False(await db.Users.AnyAsync(u => u.Id == user.Id));
        // La session de l'app est fermée en même temps
        Assert.Contains(deleted.Headers.GetValues("Set-Cookie"), c => c.StartsWith(".AspNetCore.Identity.Application=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Compte_administratif_non_supprime_avec_le_message_de_la_page()
    {
        var user = await TestAccounts.CreateAsync(factory, "AdminArticle", "User");
        using var api = factory.ClientFor(user.Id);

        var response = await api.PostAsJsonAsync("/api/account/deletion", new { password = TestAccounts.Password, confirm = true });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("SuperAdmin", (await ProblemAsync(response)).GetProperty("title").GetString());
        await using var db = factory.NewDb();
        Assert.True(await db.Users.AnyAsync(u => u.Id == user.Id));
    }

    [Fact]
    public async Task Sans_jeton_refuse()
    {
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/account/personal-data")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/account/deletion", new { })).StatusCode);
    }
}
