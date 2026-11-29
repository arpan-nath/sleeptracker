// Pages d'erreur des pages Razor (issue #64) : une réponse d'erreur sans contenu affiche la page de l'app avec le même
// code ; /api garde ProblemDetails ; la page d'erreur inattendue ne montre plus le texte « Development Mode ».
using System.Net;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed class StatusPagesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/cette-page-n-existe-pas")]
    [InlineData("/Articles/article-introuvable-64")]
    [InlineData("/Identity/Account/Manage/Email")] // page Identity masquée (HiddenAccountPages)
    public async Task Adresse_inconnue_affiche_la_page_404_de_l_app(string path)
    {
        var response = await factory.ClientFor(null).GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType?.ToString());
        Assert.Contains("<main id=\"main\"", html);
        Assert.Contains("st-auth__title", html);
        Assert.Contains("Page introuvable", html);
    }

    [Fact]
    public async Task Api_garde_ses_reponses_ProblemDetails()
    {
        var response = await factory.ClientFor(ApiFactory.UserA).GetAsync("/api/route-inconnue");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Appel_direct_de_la_page_ne_choisit_pas_le_code()
    {
        var response = await factory.ClientFor(null).GetAsync("/Home/StatusCode");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Page_d_erreur_sans_texte_de_developpement()
    {
        var html = await factory.ClientFor(null, "en").GetStringAsync("/Home/Error");

        Assert.DoesNotContain("Development Mode", html);
        Assert.Contains("Something went wrong", html);
    }
}
