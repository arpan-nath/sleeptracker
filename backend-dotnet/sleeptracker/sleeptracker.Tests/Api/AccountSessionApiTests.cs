// GET /api/account/session (issue #86) : le catalogue Matériel du client React sait si un membre a déjà une session de
// l'app (cookie), pour ne pas l'afficher en visiteur. Public, sans donnée personnelle, jamais mis en cache.
using System.Net;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

public sealed class AccountSessionApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Visiteur_sans_session()
    {
        using var visitor = factory.ClientFor(null);
        using var response = await visitor.GetAsync("/api/account/session");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("{\"signedIn\":false}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Membre_connecte_par_le_cookie_de_l_app()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var browser = await TestAccounts.LoginAsync(factory, user, "/Dashboard");
        var body = await browser.GetStringAsync("/api/account/session");
        Assert.Equal("{\"signedIn\":true}", body);
        Assert.DoesNotContain(user.Email!, body);
    }

    [Fact]
    public async Task Compte_d_administration_sans_espace_membre_reste_visiteur()
    {
        var admin = await TestAccounts.CreateAsync(factory, "AdminMateriel");
        using var browser = await TestAccounts.LoginAsync(factory, admin, "/Admin");
        Assert.Equal("{\"signedIn\":false}", await browser.GetStringAsync("/api/account/session"));
    }
}
