// Page de confidentialité (issue #60) : publique, plus le texte par défaut d'ASP.NET, trois langues sans clé manquante,
// lien vers « Mes données », et lien depuis la case de consentement de l'inscription.
using System.Net;
using System.Text.RegularExpressions;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class PrivacyPageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Visiteur_voit_la_page_sans_compte()
    {
        var response = await factory.ClientFor(null).GetAsync("/Home/Privacy");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("Use this page to detail", html);
        Assert.Single(H1().Matches(html));
        Assert.Contains("Politique de confidentialité", html);
        Assert.Contains("jamais un diagnostic médical", html);
        Assert.Contains("href=\"/Identity/Account/Manage/PersonalData\"", html);
        Assert.Contains("Me connecter pour gérer mes données", html);
    }

    [Theory]
    [InlineData("fr", "Politique de confidentialité", "Ce qui est transmis à des tiers")]
    [InlineData("en", "Privacy policy", "What goes to third parties")]
    [InlineData("es", "Política de privacidad", "Lo que se comparte con terceros")]
    public async Task Page_traduite(string culture, string title, string thirdParties)
    {
        var html = WebUtility.HtmlDecode(await factory.ClientFor(null, culture).GetStringAsync("/Home/Privacy"));

        Assert.Contains(title, html);
        Assert.Contains(thirdParties, html);
        if (culture != "en")
        {
            // Une clé absente d'un .resx s'afficherait en anglais : aucune phrase anglaise de la page ne doit rester
            Assert.DoesNotContain("What we store", html);
            Assert.DoesNotContain("Keeps you signed in.", html);
            Assert.DoesNotContain("Sign in to manage my data", html);
        }
    }

    [Fact]
    public async Task Inscription_renvoie_vers_la_politique()
    {
        var html = WebUtility.HtmlDecode(await factory.ClientFor(null).GetStringAsync("/Identity/Account/Register"));

        Assert.Contains("href=\"/Home/Privacy\"", html);
        Assert.Contains("Lire la politique de confidentialité", html);
        Assert.Contains("st-consent-help", html);
    }

    [Fact]
    public async Task Footer_renvoie_vers_la_politique()
    {
        var html = await factory.ClientFor(null).GetStringAsync("/");

        Assert.Contains("href=\"/Home/Privacy\"", html);
    }

    [GeneratedRegex("<h1[\\s>]")]
    private static partial Regex H1();
}
