using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Api;

/// <summary>
/// Double authentification du client React (/api/account/two-factor, issue #101) : mêmes règles que les pages Identity
/// Manage (activation par un premier code, codes de récupération, désactivation, nouvelle clé).
/// </summary>
public sealed class TwoFactorApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Endpoint = "/api/account/two-factor";

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    private static async Task<string> KeyAsync(HttpClient api) =>
        (await JsonAsync(await api.GetAsync(Endpoint + "/authenticator"))).GetProperty("sharedKey").GetString()!.Replace(" ", "");

    [Fact]
    public async Task Activer_avec_un_code_valide_donne_dix_codes_de_recuperation()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(user.Id, "fr");

        var state = await JsonAsync(await api.GetAsync(Endpoint));
        Assert.False(state.GetProperty("enabled").GetBoolean());

        var setup = await JsonAsync(await api.GetAsync(Endpoint + "/authenticator"));
        Assert.StartsWith("<svg", setup.GetProperty("qrSvg").GetString());
        var key = setup.GetProperty("sharedKey").GetString()!.Replace(" ", "");
        // La clé reste la même d'un affichage à l'autre
        Assert.Equal(key, await KeyAsync(api));

        using var wrong = await api.PostAsJsonAsync(Endpoint + "/enable", new { code = "12 34" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Contains("6 chiffres", (await wrong.Content.ReadAsStringAsync()));

        var codes = await JsonAsync(await api.PostAsJsonAsync(Endpoint + "/enable", new { code = Totp(key) }));
        Assert.Equal(10, codes.GetProperty("recoveryCodes").GetArrayLength());
        state = await JsonAsync(await api.GetAsync(Endpoint));
        Assert.True(state.GetProperty("enabled").GetBoolean());
        Assert.Equal(10, state.GetProperty("recoveryCodesLeft").GetInt32());

        var fresh = await JsonAsync(await api.PostAsync(Endpoint + "/recovery-codes", null));
        Assert.Equal(10, fresh.GetProperty("recoveryCodes").GetArrayLength());
        Assert.NotEqual(codes.GetProperty("recoveryCodes")[0].GetString(), fresh.GetProperty("recoveryCodes")[0].GetString());
    }

    [Fact]
    public async Task Desactiver_puis_reactiver_garde_les_anciens_codes_et_reinitialiser_change_la_cle()
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var api = factory.ClientFor(user.Id);
        var key = await KeyAsync(api);
        await JsonAsync(await api.PostAsJsonAsync(Endpoint + "/enable", new { code = Totp(key) }));

        Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsync(Endpoint + "/disable", null)).StatusCode);
        Assert.False((await JsonAsync(await api.GetAsync(Endpoint))).GetProperty("enabled").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await api.PostAsync(Endpoint + "/recovery-codes", null)).StatusCode);

        // Réactivation : les codes de récupération encore valides sont gardés, aucun nouveau n'est affiché
        var again = await JsonAsync(await api.PostAsJsonAsync(Endpoint + "/enable", new { code = Totp(key) }));
        Assert.Equal(JsonValueKind.Null, again.GetProperty("recoveryCodes").ValueKind);

        Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsync(Endpoint + "/reset", null)).StatusCode);
        Assert.False((await JsonAsync(await api.GetAsync(Endpoint))).GetProperty("enabled").GetBoolean());
        Assert.NotEqual(key, await KeyAsync(api));
        Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsync(Endpoint + "/forget-browser", null)).StatusCode);
    }

    [Fact]
    public async Task Reserve_a_l_espace_usager_avec_jeton()
    {
        using var anonymous = factory.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Endpoint)).StatusCode);
        var admin = await TestAccounts.CreateAsync(factory, "AdminArticle");
        using var api = factory.ClientFor(admin.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.GetAsync(Endpoint)).StatusCode);
    }

    // Code TOTP (RFC 6238) de l'application d'authentification, comme TwoFactorTests
    private static string Totp(string base32Key)
    {
        var key = Base32(base32Key);
        var counter = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);
        var hash = HMACSHA1.HashData(key, counter);
        var offset = hash[^1] & 0x0f;
        var binary = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static byte[] Base32(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in input.ToUpperInvariant().TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits < 8) continue;
            bytes.Add((byte)(buffer >> (bits - 8)));
            bits -= 8;
        }
        return [.. bytes];
    }
}
