// Page d'accueil « Une nuit » (issue #59) : plus aucun texte par défaut d'ASP.NET, contenu réel (forfait lu en base,
// crédits offerts, mention non médicale), liens d'action selon la connexion, trois langues et message après suppression.
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class HomePageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";

    [Fact]
    public async Task Visiteur_voit_la_vraie_page_d_accueil()
    {
        var response = await factory.ClientFor(null).GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("Welcome", html);
        Assert.DoesNotContain("learn.microsoft.com", html);
        Assert.Single(H1().Matches(html));
        // Contenu réel : forfait de la base (30 crédits pour 10 $ US) et crédits offerts à l'inscription
        Assert.Contains("30 cr", html);
        Assert.Contains("10 $ US", html);
        Assert.Contains("10 cr", html);
        Assert.Contains("jamais un diagnostic m", html);
        // Données de démonstration marquées, et tableau accessible du journal rendu sans JavaScript
        Assert.Contains("st-sample", html);
        Assert.Equal(14, NightRow().Matches(html).Count);
        // Visiteur : inscription et connexion, pas de tableau de bord
        Assert.Contains("href=\"/Identity/Account/Register\"", html);
        Assert.Contains("href=\"/Identity/Account/Login\"", html);
        Assert.DoesNotContain("Ouvrir mon tableau de bord", html);
        Assert.DoesNotContain("Blog", html);
        Assert.DoesNotContain("Boutique", html);
    }

    [Theory]
    [InlineData("en", "One night,", "never a medical diagnosis", "Start for free")]
    [InlineData("es", "Una noche,", "nunca un diagn", "Empezar gratis")]
    public async Task Page_traduite(string culture, string title, string disclaimer, string action)
    {
        var html = await factory.ClientFor(null, culture).GetStringAsync("/");

        Assert.Contains(title, html);
        Assert.Contains(disclaimer, html);
        Assert.Contains(action, html);
    }

    [Fact]
    public async Task Utilisateur_connecte_est_dirige_vers_son_tableau_de_bord()
    {
        var (client, _) = await SignedInAsync();

        var html = await client.GetStringAsync("/");

        Assert.Contains("href=\"/Dashboard\"", html);
        Assert.Contains("Ouvrir mon tableau de bord", html);
        Assert.Contains("href=\"/Credits\"", html);
        Assert.DoesNotContain("href=\"/Identity/Account/Register\"", html);
    }

    [Fact]
    public async Task Message_apres_suppression_du_compte_reste_affiche()
    {
        var (client, _) = await SignedInAsync();
        var page = await client.GetStringAsync("/Identity/Account/Manage/PersonalData");

        var deleted = await client.PostAsync("/Identity/Account/Manage/PersonalData?handler=Delete", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Input.Password"] = Password, ["Input.Confirm"] = "true", ["__RequestVerificationToken"] = Token(page)
            }));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        var home = await client.GetStringAsync(deleted.Headers.Location);

        Assert.Contains("role=\"status\"", home);
        Assert.Contains("ont été supprimés".Replace("é", "&#xE9;"), home);
    }

    private async Task<(HttpClient Client, string Email)> SignedInAsync()
    {
        _ = factory.Server;
        var email = $"accueil-{Guid.NewGuid():N}@test.local";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "User")).Succeeded);
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var login = await client.GetStringAsync("/Identity/Account/Login");
        var response = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email, ["Input.Password"] = Password, ["__RequestVerificationToken"] = Token(login)
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (client, email);
    }

    private static string Token(string page) => AntiforgeryToken().Match(page).Groups[1].Value;

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<h1[ >]")]
    private static partial Regex H1();

    [GeneratedRegex("<th scope=\"row\">N-\\d+</th>")]
    private static partial Regex NightRow();
}
