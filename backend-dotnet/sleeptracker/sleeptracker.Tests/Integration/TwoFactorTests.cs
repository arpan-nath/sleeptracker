// Double authentification par l'app complète (issue #50) : activation avec un vrai code TOTP (RFC 6238, comme une
// application d'authentification), connexion qui demande le code, codes de récupération à usage unique, désactivation.
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class TwoFactorTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";
    private const string Manage = "/Identity/Account/Manage";

    [Fact]
    public async Task Suspension_entre_les_deux_facteurs_refuse_code_et_recuperation()
    {
        var (client, userId, email) = await SignedInAsync();
        var (key, codes) = await EnableAsync(client);
        using var browser = Browser();
        await LogInAsync(browser, email);
        var page = await browser.GetStringAsync("/Identity/Account/LoginWith2fa");
        using (var db = factory.NewDb())
        {
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            user.Status = sleeptracker.Enums.AccountStatus.Suspended;
            await db.SaveChangesAsync();
        }
        var result = await browser.PostAsync("/Identity/Account/LoginWith2fa", Form(page, new() { ["Code"] = Totp(key) }));
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Equal("/Identity/Account/Login", result.Headers.Location?.OriginalString);
        result = await browser.PostAsync("/Identity/Account/LoginWithRecoveryCode", Form(page, new() { ["RecoveryCode"] = codes[0] }));
        Assert.Equal("/Identity/Account/Login", result.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/Dashboard")).StatusCode);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        Assert.Equal(10, await users.CountRecoveryCodesAsync((await users.FindByIdAsync(userId))!));
    }

    [Fact]
    public async Task Activer_avec_un_code_valide_affiche_les_codes_de_recuperation_une_seule_fois()
    {
        var (client, userId, _) = await SignedInAsync();

        var (key, codes) = await EnableAsync(client);

        Assert.Equal(10, codes.Count);
        Assert.True(await TwoFactorEnabledAsync(userId));
        Assert.Matches("^[A-Z2-7]{32}$", key);
        // Affichés une seule fois : la page renvoie ensuite vers l'état de la 2FA
        var again = await client.GetAsync($"{Manage}/ShowRecoveryCodes");
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
    }

    [Fact]
    public async Task Un_code_invalide_n_active_rien()
    {
        var (client, userId, _) = await SignedInAsync();
        var page = await client.GetStringAsync($"{Manage}/EnableAuthenticator");

        var response = await client.PostAsync($"{Manage}/EnableAuthenticator", Form(page, new() { ["Code"] = "000000" }));
        var letters = await client.PostAsync($"{Manage}/EnableAuthenticator", Form(page, new() { ["Code"] = "abcdef" }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, letters.StatusCode);
        Assert.Contains("st-code-error", await response.Content.ReadAsStringAsync());
        Assert.False(await TwoFactorEnabledAsync(userId));
    }

    [Fact]
    public async Task Avec_la_2FA_la_connexion_demande_le_code_puis_l_accepte()
    {
        var (client, _, email) = await SignedInAsync();
        var (key, _) = await EnableAsync(client);

        var browser = Browser();
        var afterPassword = await LogInAsync(browser, email);
        Assert.Equal(HttpStatusCode.Redirect, afterPassword.StatusCode);
        Assert.StartsWith("/Identity/Account/LoginWith2fa", afterPassword.Headers.Location?.OriginalString);
        // Pas encore connecté : le tableau de bord renvoie vers la connexion
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/Dashboard")).StatusCode);

        var page = await browser.GetStringAsync("/Identity/Account/LoginWith2fa");
        var wrong = await browser.PostAsync("/Identity/Account/LoginWith2fa", Form(page, new() { ["Code"] = "123456" }));
        var right = await browser.PostAsync("/Identity/Account/LoginWith2fa", Form(page, new() { ["Code"] = Totp(key) }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, right.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Dashboard")).StatusCode);
    }

    [Fact]
    public async Task Un_code_de_recuperation_fonctionne_une_seule_fois()
    {
        var (client, userId, email) = await SignedInAsync();
        var (_, codes) = await EnableAsync(client);

        var first = Browser();
        await LogInAsync(first, email);
        var page = await first.GetStringAsync("/Identity/Account/LoginWithRecoveryCode");
        var used = await first.PostAsync("/Identity/Account/LoginWithRecoveryCode", Form(page, new() { ["RecoveryCode"] = codes[0] }));

        var second = Browser();
        await LogInAsync(second, email);
        var page2 = await second.GetStringAsync("/Identity/Account/LoginWithRecoveryCode");
        var reused = await second.PostAsync("/Identity/Account/LoginWithRecoveryCode", Form(page2, new() { ["RecoveryCode"] = codes[0] }));

        Assert.Equal(HttpStatusCode.Redirect, used.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, reused.StatusCode);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        Assert.Equal(9, await users.CountRecoveryCodesAsync((await users.FindByIdAsync(userId))!));
    }

    [Fact]
    public async Task Desactiver_la_2FA_rend_la_connexion_par_mot_de_passe_seul()
    {
        var (client, userId, email) = await SignedInAsync();
        await EnableAsync(client);
        var page = await client.GetStringAsync($"{Manage}/TwoFactorAuthentication");

        var disabled = await client.PostAsync($"{Manage}/TwoFactorAuthentication?handler=Disable", Form(page, new()));

        Assert.Equal(HttpStatusCode.Redirect, disabled.StatusCode);
        Assert.False(await TwoFactorEnabledAsync(userId));
        var login = await LogInAsync(Browser(), email);
        Assert.DoesNotContain("LoginWith2fa", login.Headers.Location?.OriginalString ?? "");
    }

    [Fact]
    public async Task Sans_mot_de_passe_valide_les_pages_de_code_renvoient_vers_la_connexion()
    {
        var anonymous = Browser();

        Assert.EndsWith("/Identity/Account/Login", (await anonymous.GetAsync("/Identity/Account/LoginWith2fa")).Headers.Location?.OriginalString);
        Assert.EndsWith("/Identity/Account/Login", (await anonymous.GetAsync("/Identity/Account/LoginWithRecoveryCode")).Headers.Location?.OriginalString);
    }

    // ---------- Outils ----------

    private HttpClient Browser() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Active la 2FA par les vraies pages : lit la clé, envoie un code TOTP, récupère les codes de récupération.</summary>
    private async Task<(string Key, IReadOnlyList<string> Codes)> EnableAsync(HttpClient client)
    {
        var page = await client.GetStringAsync($"{Manage}/EnableAuthenticator");
        var key = SharedKey().Match(page).Groups[1].Value.Replace(" ", "").ToUpperInvariant();
        var enabled = await client.PostAsync($"{Manage}/EnableAuthenticator", Form(page, new() { ["Code"] = Totp(key) }));
        Assert.Equal(HttpStatusCode.Redirect, enabled.StatusCode);
        Assert.EndsWith("/ShowRecoveryCodes", enabled.Headers.Location?.OriginalString);
        var codes = await client.GetStringAsync($"{Manage}/ShowRecoveryCodes");
        return (key, RecoveryCode().Matches(codes).Select(m => m.Groups[1].Value).ToList());
    }

    private async Task<HttpResponseMessage> LogInAsync(HttpClient client, string email)
    {
        var page = await client.GetStringAsync("/Identity/Account/Login");
        return await client.PostAsync("/Identity/Account/Login", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        }));
    }

    /// <summary>Compte connecté ; role « AdminUtilisateur » seul : administrateur sans espace usager.</summary>
    private async Task<(HttpClient Client, string UserId, string Email)> SignedInAsync(string role = "User")
    {
        _ = factory.Server;
        var email = $"deux-facteurs-{Guid.NewGuid():N}@test.local";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            userId = user.Id;
        }
        var client = Browser();
        Assert.Equal(HttpStatusCode.Redirect, (await LogInAsync(client, email)).StatusCode);
        return (client, userId, email);
    }

    private async Task<bool> TwoFactorEnabledAsync(string userId)
    {
        await using var db = factory.NewDb();
        return await db.Users.Where(u => u.Id == userId).Select(u => u.TwoFactorEnabled).SingleAsync();
    }

    /// <summary>Code TOTP courant (RFC 6238 : HMAC-SHA1, pas de 30 s, 6 chiffres) pour une clé Base32.</summary>
    private static string Totp(string base32Key)
    {
        var key = Base32(base32Key);
        var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var counter = BitConverter.GetBytes(step);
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
        foreach (var c in input.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
        }
        return [.. bytes];
    }

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<p class=\"st-key\"><code>([a-z2-7 ]+)</code>")]
    private static partial Regex SharedKey();

    [GeneratedRegex("<li><code>([^<]+)</code></li>")]
    private static partial Regex RecoveryCode();
}
