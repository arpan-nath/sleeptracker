// Connexion de l'app mobile (#108) : code + PKCE, retour vers l'app (direct sur iPhone, page « Ouvrir l'app » sur
// Android), jeton de rafraîchissement à usage unique, adresse de retour inconnue refusée.
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using sleeptracker.Services.Identity;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Identity;

public sealed class MobileClientTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task L_app_mobile_se_connecte_par_code_PKCE_et_renouvelle_son_jeton()
    {
        var account = await TestAccounts.CreateAsync(factory, "User");
        var browser = await TestAccounts.LoginAsync(factory, account);
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        const string scope = $"openid profile offline_access {ApiAuth.ApiScope}";

        var authorizeUrl =
            $"/connect/authorize?client_id={ApiAuth.MobileClientId}&response_type=code&scope={Uri.EscapeDataString(scope)}" +
            $"&redirect_uri={Uri.EscapeDataString(ApiAuth.MobileRedirectUri)}&state=etat&code_challenge={challenge}&code_challenge_method=S256";

        // iPhone : redirection directe, interceptée par la session de connexion d'iOS
        var iphone = new HttpRequestMessage(HttpMethod.Get, authorizeUrl);
        iphone.Headers.UserAgent.ParseAdd("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)");
        Assert.StartsWith(ApiAuth.MobileRedirectUri + "?", (await browser.SendAsync(iphone)).Headers.Location!.OriginalString);

        // Android : le navigateur ignore la redirection vers sleeptrack:// ; page « Ouvrir l'app » avec un lien intent://
        var android = new HttpRequestMessage(HttpMethod.Get, authorizeUrl);
        android.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Linux; Android 14) Chrome/131.0 Mobile");
        var returnPage = (await browser.SendAsync(android)).Headers.Location!.OriginalString;
        Assert.StartsWith(NativeAppReturn.PagePath + "?target=", returnPage);
        var location = QueryHelpers.ParseQuery(new Uri(new Uri("http://localhost"), returnPage).Query)["target"].ToString();
        Assert.StartsWith(ApiAuth.MobileRedirectUri + "?", location);
        var page = new HttpRequestMessage(HttpMethod.Get, returnPage);
        page.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Linux; Android 14) Chrome/131.0 Mobile");
        var html = await (await browser.SendAsync(page)).Content.ReadAsStringAsync();
        Assert.Contains("href=\"intent://callback?", html);
        var code = QueryHelpers.ParseQuery(new Uri(location).Query)["code"].ToString();

        using var anonymous = factory.ClientFor(null);
        var tokens = await Json(await anonymous.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code", ["client_id"] = ApiAuth.MobileClientId, ["code"] = code,
            ["redirect_uri"] = ApiAuth.MobileRedirectUri, ["code_verifier"] = verifier
        })));
        var refresh = tokens.GetProperty("refresh_token").GetString()!;

        var renewed = await anonymous.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token", ["client_id"] = ApiAuth.MobileClientId, ["refresh_token"] = refresh
        }));
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        var access = (await Json(renewed)).GetProperty("access_token").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/support");
        request.Headers.Authorization = new("Bearer", access);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.SendAsync(request)).StatusCode);

        // Le jeton de rafraîchissement est à usage unique
        var reused = await anonymous.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token", ["client_id"] = ApiAuth.MobileClientId, ["refresh_token"] = refresh
        }));
        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);
    }

    [Fact]
    public async Task Une_adresse_de_retour_inconnue_est_refusee_par_le_client_mobile()
    {
        var account = await TestAccounts.CreateAsync(factory, "User");
        var browser = await TestAccounts.LoginAsync(factory, account);
        var authorize = await browser.GetAsync(
            $"/connect/authorize?client_id={ApiAuth.MobileClientId}&response_type=code&scope=openid" +
            $"&redirect_uri={Uri.EscapeDataString("evil://callback")}&code_challenge=abc&code_challenge_method=S256");
        Assert.DoesNotContain("evil://", authorize.Headers.Location?.ToString() ?? "");
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
