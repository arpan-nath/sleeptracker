// Page de confidentialité (issue #60) : publique, plus le texte par défaut d'ASP.NET, trois langues sans clé manquante,
// lien vers « Mes données », et lien depuis la case de consentement de l'inscription.
// Issue #67 : texte du fournisseur IA et grille sans défilement horizontal.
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

    // Issue #67 : le fournisseur IA des rapports est configurable (Ollama, issue #46), plus « aucun fournisseur choisi »
    [Theory]
    [InlineData("fr", "par exemple un modèle servi par Ollama", "Aucun fournisseur n’est encore choisi")]
    [InlineData("en", "for example a model served by Ollama", "No provider has been chosen yet")]
    [InlineData("es", "por ejemplo un modelo servido por Ollama", "Aún no se ha elegido ningún proveedor")]
    public async Task Fournisseur_ia_decrit_tel_qu_il_fonctionne(string culture, string configured, string outdated)
    {
        var html = WebUtility.HtmlDecode(await factory.ClientFor(null, culture).GetStringAsync("/Home/Privacy"));

        Assert.Contains(configured, html);
        Assert.DoesNotContain(outdated, html);
    }

    // Issue #67 : une gouttière horizontale de niveau 5 (3 rem, marges de −24 px) dépasse le padding de 12 px de
    // container-xxl et faisait défiler la page à 1280 px. Ces tests HTTP n'ont pas de navigateur : la largeur rendue
    // se vérifie à la main (375 et 1280 px) ; ici, aucune grille du contenu de la page ne doit utiliser g-5 ou gx-5.
    [Fact]
    public async Task Grille_sans_gouttiere_plus_large_que_le_conteneur()
    {
        var html = await factory.ClientFor(null).GetStringAsync("/Home/Privacy");
        var start = html.IndexOf("st-privacy\"", StringComparison.Ordinal);
        var end = html.IndexOf("</main>", start, StringComparison.Ordinal);

        Assert.True(start >= 0 && end > start);
        Assert.DoesNotMatch(WideGutter(), html[start..end]);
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

    [GeneratedRegex("class=\"[^\"]*\\bgx?-(?:(?:sm|md|lg|xl|xxl)-)?5\\b")]
    private static partial Regex WideGutter();
}
