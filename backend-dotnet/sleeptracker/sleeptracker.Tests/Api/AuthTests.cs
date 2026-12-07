// Duende IdentityServer + jetons d'accès (issue #45) : /api exige un jeton avec la portée « sleeptrack.api »,
// le client MCP n'obtient que sa portée et ne peut pas appeler les endpoints des utilisateurs, le client React passe
// par authorization code + PKCE, et les pages Razor fonctionnent toujours avec le cookie.
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.DTOs.Dashboard;
using sleeptracker.Models;
using sleeptracker.Services.Identity;

namespace sleeptracker.Tests.Api;

public sealed partial class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private HttpClient Anonymous() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpResponseMessage> RequestTokenAsync(string clientId, string secret, string scope) =>
        await Anonymous().PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials", ["client_id"] = clientId, ["client_secret"] = secret, ["scope"] = scope
        }));

    private const string ReactRedirect = "http://localhost:5173/app/callback";

    /// <summary>Client connecté par la vraie page Identity (cookie conservé), avec un compte créé au besoin.</summary>
    private async Task<HttpClient> SignedInClientAsync(string email)
    {
        _ = factory.Server;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            if (await users.FindByEmailAsync(email) is null)
            {
                var account = new AppUser
                {
                    UserName = email, Email = email, Timezone = "America/Toronto",
                    TargetSleepHours = 8, Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1)
                };
                Assert.True((await users.CreateAsync(account, "MotDePasse123!")).Succeeded);
                Assert.True((await users.AddToRoleAsync(account, "User")).Succeeded);
            }
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email, ["Input.Password"] = "MotDePasse123!",
            ["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    /// <summary>
    /// Jeton d'accès obtenu comme le client React : authorization code + PKCE avec la session de l'app,
    /// puis échange du code contre le jeton.
    /// </summary>
    private async Task<string> UserTokenAsync(string email, string scope = $"openid profile {ApiAuth.ApiScope}") =>
        (await TokensAsync(await SignedInClientAsync(email), scope)).GetProperty("access_token").GetString()!;

    /// <summary>Réponse de /connect/token (jeton d'accès et jeton d'identité) pour un client déjà connecté par cookie.</summary>
    private async Task<JsonElement> TokensAsync(HttpClient client, string scope = $"openid profile {ApiAuth.ApiScope}")
    {
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        var authorize = await client.GetAsync(
            $"/connect/authorize?client_id={ApiAuth.ReactClientId}&response_type=code&scope={Uri.EscapeDataString(scope)}" +
            $"&redirect_uri={Uri.EscapeDataString(ReactRedirect)}&state=etat&code_challenge={challenge}&code_challenge_method=S256");
        var location = authorize.Headers.Location!;
        Assert.StartsWith(ReactRedirect, location.ToString());
        var code = QueryHelpers.ParseQuery(location.Query)["code"].ToString();

        var token = await Anonymous().PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code", ["client_id"] = ApiAuth.ReactClientId, ["code"] = code,
            ["redirect_uri"] = ReactRedirect, ["code_verifier"] = verifier
        }));
        var body = await token.Content.ReadAsStringAsync();
        Assert.True(token.IsSuccessStatusCode, body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    // ---------- Déconnexion : retour dans l'interface qui l'a demandée (issue #86) ----------

    [Theory]
    [InlineData("http://localhost:5173/app/")]
    [InlineData("http://localhost:5173/app/home")]
    public async Task La_deconnexion_lancee_par_React_revient_dans_le_client_React(string returnUrl)
    {
        var client = await SignedInClientAsync($"logout-react-{Guid.NewGuid():N}@test.local");
        var idToken = (await TokensAsync(client)).GetProperty("id_token").GetString()!;

        // Comme oidc-client-ts (signoutRedirect) : point de fin de session avec l'adresse de retour enregistrée
        var endSession = await client.GetAsync($"/connect/endsession?id_token_hint={idToken}" +
            $"&post_logout_redirect_uri={Uri.EscapeDataString(returnUrl)}");
        var logoutPage = endSession.Headers.Location!;
        Assert.Contains("/Identity/Account/Logout", logoutPage.ToString());
        Assert.Contains("logoutId=", logoutPage.ToString());

        var page = await client.GetStringAsync(logoutPage);
        Assert.Contains($"href=\"{returnUrl}\"", page);
        Assert.Contains("href=\"/app/articles\"", page);
        Assert.Contains("href=\"/app/equipment\"", page);
        var logoutId = Regex.Match(page, "name=\"LogoutId\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(logoutId);

        var post = await client.PostAsync("/Identity/Account/Logout?returnUrl=%2F", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["LogoutId"] = logoutId, ["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value
        }));
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal(returnUrl, post.Headers.Location!.ToString());
        // La session de l'app est bien fermée
        var dashboard = await client.GetAsync("/Dashboard");
        Assert.Contains("/Identity/Account/Login", dashboard.Headers.Location!.ToString());
    }

    [Fact]
    public async Task La_deconnexion_depuis_Razor_revient_a_l_accueil_Razor()
    {
        var client = await SignedInClientAsync($"logout-razor-{Guid.NewGuid():N}@test.local");
        var page = await client.GetStringAsync("/Identity/Account/Logout");
        Assert.Contains("href=\"/\"", page);

        var post = await client.PostAsync("/Identity/Account/Logout?returnUrl=%2F", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value
        }));
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal("/", post.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Un_logoutId_inconnu_ne_redirige_pas_ailleurs()
    {
        var client = await SignedInClientAsync($"logout-inconnu-{Guid.NewGuid():N}@test.local");
        var page = await client.GetStringAsync("/Identity/Account/Logout?logoutId=inconnu");
        var post = await client.PostAsync("/Identity/Account/Logout?returnUrl=%2F", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["LogoutId"] = "inconnu", ["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value
        }));
        Assert.Equal("/", post.Headers.Location!.ToString());
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static HttpRequestMessage Get(string path, string token) =>
        new(HttpMethod.Get, path) { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) } };

    [Fact]
    public async Task Le_document_de_decouverte_annonce_le_point_de_jeton_et_les_portees()
    {
        var doc = JsonDocument.Parse(await Anonymous().GetStringAsync("/.well-known/openid-configuration")).RootElement;

        Assert.EndsWith("/connect/token", doc.GetProperty("token_endpoint").GetString());
        var scopes = doc.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()).ToList();
        Assert.Contains(ApiAuth.ApiScope, scopes);
        Assert.Contains(ApiAuth.McpScope, scopes);
    }

    [Fact]
    public async Task Un_jeton_utilisateur_donne_acces_a_ses_donnees()
    {
        var token = await UserTokenAsync("jeton@test.local");

        var response = await Anonymous().SendAsync(Get("/api/dashboard?period=7", token));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(7, (await response.Content.ReadFromJsonAsync<DashboardDto>())!.Period);
    }

    [Fact]
    public async Task Un_jeton_sans_la_portee_api_est_refuse_403()
    {
        var token = await UserTokenAsync("jeton@test.local", scope: "openid profile");

        var response = await Anonymous().SendAsync(Get("/api/dashboard", token));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Un_jeton_invalide_donne_401()
    {
        var response = await Anonymous().SendAsync(Get("/api/dashboard", "pas.un.jeton"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Le_client_MCP_obtient_un_jeton_mais_ne_peut_pas_appeler_les_endpoints_des_utilisateurs()
    {
        var tokenResponse = await RequestTokenAsync(ApiAuth.McpClientId, ApiFactory.McpSecret, ApiAuth.McpScope);
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var token = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync()).RootElement
            .GetProperty("access_token").GetString()!;

        var dashboard = await Anonymous().SendAsync(Get("/api/dashboard", token));
        Assert.Equal(HttpStatusCode.Forbidden, dashboard.StatusCode);
        // Jeton machine, pas un compte administratif : aucun signal d'espace admin (#70).
        Assert.False(dashboard.Headers.Contains("X-SleepTrack-Space"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Anonymous().SendAsync(Get("/api/sleep-entries", token))).StatusCode);
    }

    [Fact]
    public async Task Le_client_MCP_ne_peut_pas_demander_la_portee_des_utilisateurs()
    {
        var response = await RequestTokenAsync(ApiAuth.McpClientId, ApiFactory.McpSecret, ApiAuth.ApiScope);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invalid_scope", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Un_mauvais_secret_MCP_est_refuse()
    {
        var response = await RequestTokenAsync(ApiAuth.McpClientId, "mauvais-secret", ApiAuth.McpScope);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invalid_client", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Le_client_React_passe_par_la_page_de_connexion_avec_PKCE()
    {
        const string redirect = "http://localhost:5173/app/callback";
        var authorize = $"/connect/authorize?client_id={ApiAuth.ReactClientId}&response_type=code&scope=openid%20{ApiAuth.ApiScope}" +
                        $"&redirect_uri={Uri.EscapeDataString(redirect)}&state=etat";

        var withPkce = await Anonymous().GetAsync(authorize + "&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256");
        var withoutPkce = await Anonymous().GetAsync(authorize);

        Assert.True(withPkce.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther, withPkce.StatusCode.ToString());
        Assert.StartsWith("/Identity/Account/Login", withPkce.Headers.Location?.PathAndQuery);
        Assert.DoesNotContain("/Identity/Account/Login", withoutPkce.Headers.Location?.ToString() ?? "");
    }

    [Fact]
    public async Task Avec_le_cookie_les_pages_Razor_fonctionnent_mais_l_api_exige_un_jeton()
    {
        var client = await SignedInClientAsync("cookie@test.local");

        var dashboard = await client.GetAsync("/Dashboard");
        Assert.True(dashboard.StatusCode == HttpStatusCode.OK, await dashboard.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Le_hub_accepte_un_jeton_utilisateur_dans_la_query_string()
    {
        var token = await UserTokenAsync("jeton@test.local");

        var withToken = await Anonymous().PostAsync(
            $"/hubs/score/negotiate?negotiateVersion=1&access_token={Uri.EscapeDataString(token)}", null);
        var withoutToken = await Anonymous().PostAsync("/hubs/score/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.OK, withToken.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, withoutToken.StatusCode);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
