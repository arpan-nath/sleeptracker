using System.Net;
using Microsoft.AspNetCore.Hosting;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

/// <summary>
/// Build React servi par le backend en production (issue #86) : fichiers sous /app, index.html pour les liens directs,
/// et Razor, l'API et l'authentification inchangés à côté.
/// </summary>
public sealed class ReactClientHostingTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "sleeptracker-react-" + Guid.NewGuid().ToString("N"))).FullName;

    private HttpClient Client()
    {
        File.WriteAllText(Path.Combine(_root, "index.html"), "<!doctype html><div id=\"root\">client-react</div>");
        Directory.CreateDirectory(Path.Combine(_root, "assets"));
        File.WriteAllText(Path.Combine(_root, "assets", "index-abc123.js"), "console.log('react')");
        return factory.WithWebHostBuilder(b => b.UseSetting("ReactClient:RootPath", _root))
            .CreateClient(new() { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task Liens_directs_et_rafraichissement_recoivent_index_html()
    {
        using var client = Client();
        foreach (var path in new[] { "/app/", "/app/admin/users/abc", "/app/writer/articles/12/edit", "/app/inconnu" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("client-react", await response.Content.ReadAsStringAsync());
            Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        }
    }

    [Fact]
    public async Task Fichiers_du_build_servis_avec_cache_long()
    {
        using var client = Client();
        using var response = await client.GetAsync("/app/assets/index-abc123.js");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("console.log('react')", await response.Content.ReadAsStringAsync());
        Assert.Contains("immutable", response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task Razor_API_et_connexion_restent_servis_a_cote()
    {
        using var client = Client();
        using var razor = await client.GetAsync("/Articles");
        Assert.Equal(HttpStatusCode.OK, razor.StatusCode);
        Assert.DoesNotContain("client-react", await razor.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/.well-known/openid-configuration")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Identity/Account/Login")).StatusCode);
    }

    [Fact]
    public async Task Sans_build_configure_rien_n_est_servi_sous_app()
    {
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });
        using var response = await client.GetAsync("/app/assets/index-abc123.js");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }
}
