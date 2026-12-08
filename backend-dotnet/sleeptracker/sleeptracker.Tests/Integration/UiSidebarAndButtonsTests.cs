// Tests UI (issue #77) : affleurement des boutons secondaires (.btn-st-ghost) synchronisé dans les deux
// components.css, vraie barre latérale (conteneur + icônes SVG 20 px + état actif) sur « Mon compte » et
// « Administration », et discipline des tokens CSS (aucune couleur en dur ni :root dans les feuilles de page).
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class UiSidebarAndButtonsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";
    private const string Manage = "/Identity/Account/Manage";

    // ---------- Barre latérale « Mon compte » (HTML rendu) ----------

    [Theory]
    [InlineData("", 4)]
    [InlineData("/ChangePassword", 4)]
    [InlineData("/TwoFactorAuthentication", 4)]
    [InlineData("/PersonalData", 4)]
    public async Task Navigation_du_compte_utilisateur_affiche_des_icones_svg_20px_et_un_lien_actif(string page, int expectedLinks)
    {
        var client = await SignedInAsync();

        var html = await client.GetStringAsync(Manage + page);

        Assert.Contains("st-account__aside", html);
        var navMatch = AccountNavBlock().Match(html);
        Assert.True(navMatch.Success, "Le conteneur <nav class=\"st-account__nav\"> doit être présent.");
        var navHtml = navMatch.Value;

        var links = AccountLink().Matches(navHtml);
        Assert.Equal(expectedLinks, links.Count);

        foreach (Match link in links)
        {
            var inner = link.Value;
            Assert.Matches(InlineSvg20Px(), inner);
            Assert.Contains("stroke=\"currentColor\"", inner);
            Assert.Contains("aria-hidden=\"true\"", inner);
            Assert.Matches(SpanLabel(), inner);
        }

        Assert.Single(AriaCurrentPage().Matches(navHtml));
    }

    [Fact]
    public async Task Navigation_du_compte_admin_affiche_les_icones_svg_et_le_lien_administration()
    {
        var client = await SignedInAsync(role: "SuperAdmin");

        var html = await client.GetStringAsync($"{Manage}/ChangePassword");

        var navMatch = AccountNavBlock().Match(html);
        Assert.True(navMatch.Success);
        var navHtml = navMatch.Value;

        var links = AccountLink().Matches(navHtml);
        Assert.Equal(3, links.Count);

        foreach (Match link in links)
        {
            var inner = link.Value;
            Assert.Matches(InlineSvg20Px(), inner);
            Assert.Contains("stroke=\"currentColor\"", inner);
            Assert.Contains("aria-hidden=\"true\"", inner);
            Assert.Matches(SpanLabel(), inner);
        }

        Assert.Contains("/Admin", navHtml);
        Assert.Single(AriaCurrentPage().Matches(navHtml));
    }

    // ---------- Bouton secondaire .btn-st-ghost & parité components.css ----------

    [Theory]
    [InlineData("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/components.css")]
    [InlineData("documentation/templates/shared/components.css")]
    public void Bouton_secondaire_definit_une_surface_au_repos_en_clair_et_en_sombre(string relativePath)
    {
        var css = StripComments(ReadRepoFile(relativePath));

        var lightBlock = ExtractRuleBlock(css, @"(?:^|\})\s*\.btn-st-ghost\s*\{");
        Assert.True(lightBlock is not null, $"{relativePath} doit définir .btn-st-ghost.");
        Assert.Matches(@"--bs-btn-bg\s*:\s*var\(--st-", lightBlock);
        Assert.Matches(@"--bs-btn-border-color\s*:", lightBlock);
        Assert.Matches(@"--bs-btn-hover-bg\s*:", lightBlock);
        Assert.Matches(@"--bs-btn-active-bg\s*:", lightBlock);

        var darkBlock = ExtractRuleBlock(css, @"\[data-bs-theme=""dark""\]\s+\.btn-st-ghost\s*\{");
        Assert.True(darkBlock is not null, $"{relativePath} doit définir [data-bs-theme=\"dark\"] .btn-st-ghost.");
        Assert.Matches(@"--bs-btn-bg\s*:\s*var\(--st-soft\)", darkBlock);
    }

    [Fact]
    public void Components_css_mvc_et_templates_restent_synchronises_pour_btn_st_ghost_sans_ecrasement()
    {
        var mvcCss = StripComments(ReadRepoFile("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/components.css"));
        var docCss = StripComments(ReadRepoFile("documentation/templates/shared/components.css"));

        var mvcLight = NormalizeWhitespace(ExtractRuleBlock(mvcCss, @"(?:^|\})\s*\.btn-st-ghost\s*\{") ?? "");
        var docLight = NormalizeWhitespace(ExtractRuleBlock(docCss, @"(?:^|\})\s*\.btn-st-ghost\s*\{") ?? "");
        Assert.NotEmpty(mvcLight);
        Assert.Equal(mvcLight, docLight);

        var mvcDark = NormalizeWhitespace(ExtractRuleBlock(mvcCss, @"\[data-bs-theme=""dark""\]\s+\.btn-st-ghost\s*\{") ?? "");
        var docDark = NormalizeWhitespace(ExtractRuleBlock(docCss, @"\[data-bs-theme=""dark""\]\s+\.btn-st-ghost\s*\{") ?? "");
        Assert.NotEmpty(mvcDark);
        Assert.Equal(mvcDark, docDark);

        // Vérifie qu'on n'a pas écrasé un fichier par l'autre (les règles historiques des templates restent présentes côté doc seulement)
        Assert.Contains(".form-group", docCss);
        Assert.DoesNotContain(".form-group", mvcCss);
    }

    // ---------- Système unifié de barre latérale & discipline des tokens ----------

    [Theory]
    [InlineData("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/account.css")]
    [InlineData("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin.css")]
    [InlineData("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/articles.css")]
    [InlineData("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/equipment.css")]
    [InlineData("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-articles.css")]
    public void Feuilles_de_page_n_ont_ni_root_ni_couleur_en_dur(string relativePath)
    {
        var css = StripComments(ReadRepoFile(relativePath));

        Assert.DoesNotMatch(@":root\b", css);
        Assert.DoesNotMatch(@"#[0-9a-fA-F]{3,8}\b", css);
        Assert.DoesNotMatch(@"\brgba?\s*\(", css);
        Assert.DoesNotMatch(@"\bhsla?\s*\(", css);
    }

    [Fact]
    public void Account_css_definit_une_vraie_barre_laterale_carte_et_etat_actif_contraste()
    {
        var css = StripComments(ReadRepoFile("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/account.css"));

        var navBlock = ExtractRuleBlock(css, @"\.st-account__nav\s*\{");
        Assert.True(navBlock is not null, "account.css doit définir .st-account__nav.");
        Assert.Contains("var(--st-card-bg)", navBlock);
        Assert.Contains("var(--bs-border-color)", navBlock);
        Assert.Contains("var(--st-card-radius)", navBlock);
        Assert.Contains("var(--st-card-shadow)", navBlock);

        var linkBlock = ExtractRuleBlock(css, @"\.st-account__link\s*\{");
        Assert.True(linkBlock is not null);
        Assert.Contains("var(--st-muted)", linkBlock);

        var activeBlock = ExtractRuleBlock(css, @"\.st-account__link\[aria-current=""page""\]\s*\{");
        Assert.True(activeBlock is not null);
        Assert.Contains("var(--st-brand-strong)", activeBlock);
        Assert.Contains("var(--st-on-brand)", activeBlock);

        Assert.Contains(".st-account__aside", css);
        Assert.Contains("position: sticky", css);
        Assert.Contains("prefers-reduced-motion", css);
    }

    [Fact]
    public void Admin_css_unifie_la_barre_laterale_elargit_intro_et_fournit_les_panneaux_vue_d_ensemble()
    {
        var css = StripComments(ReadRepoFile("backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin.css"));

        var navBlock = ExtractRuleBlock(css, @"\.st-admin__nav\s*\{");
        Assert.True(navBlock is not null, "admin.css doit définir .st-admin__nav.");
        Assert.Contains("var(--st-card-bg)", navBlock);
        Assert.Contains("var(--bs-border-color)", navBlock);
        Assert.Contains("var(--st-card-radius)", navBlock);
        Assert.Contains("var(--st-card-shadow)", navBlock);

        var activeBlock = ExtractRuleBlock(css, @"\.st-admin__link\[aria-current[^\]]*\]\s*\{");
        Assert.True(activeBlock is not null);
        Assert.Contains("var(--st-brand-strong)", activeBlock);
        Assert.Contains("var(--st-on-brand)", activeBlock);

        var introBlock = ExtractRuleBlock(css, @"\.st-admin__intro\s*\{");
        Assert.True(introBlock is not null);
        var maxWidthMatch = Regex.Match(introBlock, @"max-width\s*:\s*(\d+(?:\.\d+)?)rem");
        Assert.True(maxWidthMatch.Success, ".st-admin__intro doit définir un max-width en rem.");
        Assert.True(double.Parse(maxWidthMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) >= 50.0,
            "max-width de .st-admin__intro doit être élargi (>= 50rem).");

        Assert.Contains(".st-admin__grid", css);
        Assert.Contains(".st-admin__panel", css);
        Assert.Contains(".st-admin__quick", css);
        Assert.Contains(".st-admin__feed", css);
        Assert.Contains("prefers-reduced-motion", css);
    }

    // ---------- Outils ----------

    private async Task<HttpClient> SignedInAsync(string role = "User")
    {
        _ = factory.Server;
        var email = $"ui-sidebar-{Guid.NewGuid():N}@test.local";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                Timezone = "UTC",
                TargetSleepHours = 8,
                Goal = "Test",
                DateOfBirth = new DateOnly(2000, 1, 1)
            };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);

            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role))
                Assert.True((await roles.CreateAsync(new IdentityRole(role))).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", Form(page, new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = Password
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private static string ReadRepoFile(string relativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        var fullPath = Path.Combine(dir!.FullName, relativePath);
        Assert.True(File.Exists(fullPath), $"Fichier introuvable : {fullPath}");
        return File.ReadAllText(fullPath);
    }

    private static string StripComments(string css) =>
        Regex.Replace(css, @"/\*[\s\S]*?\*/", string.Empty);

    private static string? ExtractRuleBlock(string css, string selectorPattern)
    {
        var match = Regex.Match(css, selectorPattern);
        if (!match.Success) return null;
        var start = match.Index + match.Length;
        var end = css.IndexOf('}', start);
        return end < 0 ? null : css[start..end];
    }

    private static string NormalizeWhitespace(string value) =>
        Regex.Replace(value.Trim(), @"\s+", " ");

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex(@"<nav\b[^>]*class=""[^""]*\bst-account__nav\b[^""]*""[^>]*>[\s\S]*?</nav>")]
    private static partial Regex AccountNavBlock();

    [GeneratedRegex(@"<a\b[^>]*class=""[^""]*\bst-account__link\b[^""]*""[^>]*>[\s\S]*?</a>")]
    private static partial Regex AccountLink();

    [GeneratedRegex(@"<svg\b[^>]*width=""20""[^>]*height=""20""[^>]*>[\s\S]*?</svg>")]
    private static partial Regex InlineSvg20Px();

    [GeneratedRegex(@"<span>[^<]+</span>")]
    private static partial Regex SpanLabel();

    [GeneratedRegex(@"aria-current=""page""")]
    private static partial Regex AriaCurrentPage();
}
