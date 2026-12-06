using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using sleeptracker.Services.Identity;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

/// <summary>
/// Connexion d'un administrateur pur lancée par le client React (issue #86) : l'échange OpenID Connect doit aboutir
/// (retour vers /app/callback avec un code), au lieu d'être détourné vers l'administration Razor.
/// </summary>
public sealed class AdminReactLoginTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ReactRedirect = "http://localhost:5173/app/callback";

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string AuthorizeUrl()
    {
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(Base64Url(RandomNumberGenerator.GetBytes(32)))));
        return $"/connect/authorize?client_id={ApiAuth.ReactClientId}&response_type=code&scope={Uri.EscapeDataString($"openid {ApiAuth.ApiScope}")}" +
               $"&redirect_uri={Uri.EscapeDataString(ReactRedirect)}&state=etat&code_challenge={challenge}&code_challenge_method=S256";
    }

    private async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string returnUrl)
    {
        var token = TestAccounts.Token(await client.GetStringAsync("/Identity/Account/Login"));
        return await client.PostAsync("/Identity/Account/Login?returnUrl=" + Uri.EscapeDataString(returnUrl),
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Email"] = email, ["Input.Password"] = TestAccounts.Password, ["__RequestVerificationToken"] = token
            }));
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("AdminArticle")]
    public async Task Admin_pur_connecte_depuis_React_revient_dans_React(string role)
    {
        var admin = await TestAccounts.CreateAsync(factory, role);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Comme oidc-client-ts : /connect/authorize renvoie vers la connexion avec le retour vers le protocole
        var authorize = await client.GetAsync(AuthorizeUrl());
        var loginUrl = authorize.Headers.Location!.ToString();
        var returnUrl = QueryHelpers.ParseQuery(new Uri(new Uri("http://localhost"), loginUrl).Query)["ReturnUrl"].ToString();
        Assert.StartsWith("/connect/authorize/callback", returnUrl);

        using var login = await LoginAsync(client, admin.Email!, returnUrl);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal(returnUrl, login.Headers.Location!.ToString());

        var callback = await client.GetAsync(returnUrl);
        var location = callback.Headers.Location!.ToString();
        Assert.StartsWith(ReactRedirect, location);
        Assert.Contains("code=", location);
    }

    [Fact]
    public async Task Admin_pur_connecte_depuis_Razor_reste_dans_Razor()
    {
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        // Un retour vers l'espace usager reste ignoré pour un admin pur : accueil de l'administration Razor
        using var login = await LoginAsync(client, admin.Email!, "/Tracking");
        Assert.Equal("/Admin", login.Headers.Location!.ToString());
        using var reactAdmin = await LoginAsync(factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }), admin.Email!, "/app/admin/users");
        Assert.Equal("/app/admin/users", reactAdmin.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("/app/")]
    [InlineData("/app")]
    [InlineData("/app/articles")]
    [InlineData("/app/tracking?date=2026-12-01")]
    public async Task Admin_pur_connecte_depuis_un_ecran_React_public_reste_dans_React(string returnUrl)
    {
        // Bouton « Connexion » de l'en-tête ou de la page 404 React : le retour vise un écran React hors administration.
        // Un admin pur n'a pas d'espace usager : il arrive à l'administration React, pas à celle de Razor.
        var admin = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var login = await LoginAsync(client, admin.Email!, returnUrl);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/app/admin", login.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Compte_mixte_redacteur_admin_garde_le_retour_de_chaque_interface()
    {
        var mixed = await TestAccounts.CreateAsync(factory, "Redacteur", "AdminArticle");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var login = await LoginAsync(client, mixed.Email!, "/app/tracking");
        Assert.Equal("/app/tracking", login.Headers.Location!.ToString());
        using var razor = await LoginAsync(factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }), mixed.Email!, "/Tracking");
        Assert.Equal("/Tracking", razor.Headers.Location!.ToString());
    }
}
