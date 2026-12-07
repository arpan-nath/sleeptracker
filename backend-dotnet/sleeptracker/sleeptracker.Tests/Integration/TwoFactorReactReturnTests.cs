// Double authentification ouverte depuis le client React (issue #92) : la page Razor et ses suites (activation, codes
// de récupération, actions POST) gardent le retour React ; header et navigation du compte mènent aux écrans /app/….
// Ouverte depuis Razor, rien ne change. Seul un chemin local React validé est repris (pas de redirection ouverte).
using System.Net;
using System.Text.RegularExpressions;

namespace sleeptracker.Tests.Integration;

public sealed partial class TwoFactorTests
{
    private const string ReactReturn = "ReturnUrl=%2Fapp%2Fprofile";

    [Fact]
    public async Task Depuis_React_header_et_navigation_du_compte_menent_aux_ecrans_React()
    {
        var (client, _, _) = await SignedInAsync();

        var html = await client.GetStringAsync($"{Manage}/TwoFactorAuthentication?ReturnUrl=/app/profile");

        // Header : menu principal et menu du compte dans React, jamais les chemins Razor non relayés par Vite
        Assert.Contains("href=\"/app/tracking\"", html);
        Assert.Contains("href=\"/app/reports\"", html);
        Assert.DoesNotContain("href=\"/Tracking\"", html);
        Assert.DoesNotContain("href=\"/Dashboard\"", html);
        // Navigation du compte : profil, mot de passe, mes données dans React ; la 2FA garde le retour
        var nav = AccountNav().Match(html).Value;
        Assert.Contains("href=\"/app/profile\"", nav);
        Assert.Contains("href=\"/app/account/password\"", nav);
        Assert.Contains("href=\"/app/account/data\"", nav);
        Assert.Contains($"href=\"/Identity/Account/Manage/TwoFactorAuthentication?{ReactReturn}\"", nav);
        Assert.DoesNotContain("href=\"/Identity/Account/Manage\"", nav);
        Assert.DoesNotContain("Manage/ChangePassword\"", nav);
        Assert.DoesNotContain("Manage/PersonalData\"", nav);
        // Lien vers l'activation : le retour suit
        Assert.Contains($"href=\"/Identity/Account/Manage/EnableAuthenticator?{ReactReturn}\"", html);
    }

    [Fact]
    public async Task Depuis_Razor_la_page_2FA_garde_ses_liens_Razor()
    {
        var (client, _, _) = await SignedInAsync();

        var html = await client.GetStringAsync($"{Manage}/TwoFactorAuthentication");

        Assert.Contains("href=\"/Tracking\"", html);
        Assert.DoesNotContain("href=\"/app/", html);
        Assert.DoesNotContain("ReturnUrl=", AccountNav().Match(html).Value);
        Assert.Contains("href=\"/Identity/Account/Manage/ChangePassword\"", html);
        Assert.Contains("href=\"/Identity/Account/Manage/PersonalData\"", html);
        Assert.Contains("href=\"/Identity/Account/Manage/EnableAuthenticator\"", html);
    }

    [Theory]
    [InlineData("https://exemple.invalid/app/profile")]
    [InlineData("//exemple.invalid/app/profile")]
    [InlineData("/app/../Reports")]
    [InlineData("/app/%2e%2e/Reports")]
    public async Task Un_retour_externe_ou_qui_sort_de_app_n_est_pas_repris(string returnUrl)
    {
        var (client, _, _) = await SignedInAsync();

        var html = await client.GetStringAsync($"{Manage}/TwoFactorAuthentication?ReturnUrl={Uri.EscapeDataString(returnUrl)}");

        Assert.Contains("href=\"/Tracking\"", html);
        Assert.DoesNotContain("href=\"/app/", html);
        Assert.DoesNotContain("ReturnUrl=", AccountNav().Match(html).Value);
        // Aucun lien ni formulaire ne reprend ce retour (le sélecteur de langue renvoie seulement à la page courante)
        Assert.DoesNotContain("href=\"https://exemple.invalid", html);
        Assert.DoesNotContain("href=\"//exemple.invalid", html);
        Assert.Contains("href=\"/Identity/Account/Manage/EnableAuthenticator\"", html);
    }

    [Fact]
    public async Task Depuis_React_activation_et_codes_de_recuperation_gardent_le_retour()
    {
        var (client, _, _) = await SignedInAsync();
        var enable = $"{Manage}/EnableAuthenticator?ReturnUrl=/app/profile";
        var page = await client.GetStringAsync(enable);
        Assert.Contains("href=\"/app/tracking\"", page);
        Assert.Contains($"href=\"/Identity/Account/Manage/TwoFactorAuthentication?{ReactReturn}\"", page);
        var key = SharedKey().Match(page).Groups[1].Value.Replace(" ", "").ToUpperInvariant();

        // Code invalide : la page réaffichée reste dans React
        var invalid = await client.PostAsync(enable, Form(page, new() { ["Code"] = "000000" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.Contains("href=\"/app/tracking\"", await invalid.Content.ReadAsStringAsync());

        var enabled = await client.PostAsync(enable, Form(page, new() { ["Code"] = Totp(key) }));
        Assert.Equal(HttpStatusCode.Redirect, enabled.StatusCode);
        Assert.Equal($"/Identity/Account/Manage/ShowRecoveryCodes?{ReactReturn}", enabled.Headers.Location?.OriginalString);

        var codes = await client.GetStringAsync(enabled.Headers.Location!.OriginalString);
        Assert.Contains("href=\"/app/tracking\"", codes);
        Assert.Contains($"href=\"/Identity/Account/Manage/TwoFactorAuthentication?{ReactReturn}\"", codes);
        // Rechargée : les codes ne sont plus affichés, le retour vers la 2FA garde React
        var again = await client.GetAsync(enabled.Headers.Location!.OriginalString);
        Assert.Equal($"/Identity/Account/Manage/TwoFactorAuthentication?{ReactReturn}", again.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Depuis_React_les_actions_de_la_page_2FA_gardent_le_retour()
    {
        var (client, _, _) = await SignedInAsync();
        await EnableAsync(client);
        var url = $"{Manage}/TwoFactorAuthentication?ReturnUrl=/app/profile";
        var page = await client.GetStringAsync(url);

        // Formulaires : le retour suit dans l'action de chaque bouton
        var actions = Regex.Matches(page, "<form method=\"post\" action=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        foreach (var handler in new[] { "RecoveryCodes", "Disable", "Reset" })
            Assert.Contains(actions, a => a.StartsWith("/Identity/Account/Manage/TwoFactorAuthentication?")
                                          && a.Contains($"handler={handler}") && a.Contains(ReactReturn));

        var recovery = await client.PostAsync($"{Manage}/TwoFactorAuthentication?handler=RecoveryCodes&{ReactReturn}", Form(page, new()));
        Assert.Equal($"/Identity/Account/Manage/ShowRecoveryCodes?{ReactReturn}", recovery.Headers.Location?.OriginalString);

        var disabled = await client.PostAsync($"{Manage}/TwoFactorAuthentication?handler=Disable&{ReactReturn}", Form(page, new()));
        Assert.Equal($"/Identity/Account/Manage/TwoFactorAuthentication?{ReactReturn}", disabled.Headers.Location?.OriginalString);

        var reset = await client.PostAsync($"{Manage}/TwoFactorAuthentication?handler=Reset&{ReactReturn}", Form(page, new()));
        Assert.Equal($"/Identity/Account/Manage/EnableAuthenticator?{ReactReturn}", reset.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Depuis_Razor_les_redirections_de_la_2FA_restent_sans_retour()
    {
        var (client, _, _) = await SignedInAsync();
        await EnableAsync(client);
        var page = await client.GetStringAsync($"{Manage}/TwoFactorAuthentication");

        var disabled = await client.PostAsync($"{Manage}/TwoFactorAuthentication?handler=Disable", Form(page, new()));

        Assert.Equal("/Identity/Account/Manage/TwoFactorAuthentication", disabled.Headers.Location?.OriginalString);
    }

    [Fact]
    public void Le_lien_2FA_du_client_React_transmet_le_retour()
    {
        var nav = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "src", "profile", "AccountNav.tsx"));

        // Le lien vers la page Identity (seul lien non React) porte un ReturnUrl vers l'écran React courant du compte
        Assert.Matches(@"page: '2fa', href: backendRoutes\.accountTwoFactor[^}]*react: false", nav);
        Assert.Matches(@"link\.react \? link\.href : link\.href \+ '\?ReturnUrl=' \+ encodeURIComponent\(returnTo\[current\]\)", nav);
        Assert.Matches(@"profile: appRoutes\.profile, password: appRoutes\.accountPassword, data: appRoutes\.accountData", nav);
        Assert.Contains("href={href(link)}", nav);
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "frontend-react", "src")))
                return dir.FullName;
        throw new InvalidOperationException("Dossier frontend-react introuvable : lancer les tests depuis une copie complète du dépôt.");
    }

    [GeneratedRegex("<nav class=\"st-account__nav\"[\\s\\S]*?</nav>")]
    private static partial Regex AccountNav();
}
