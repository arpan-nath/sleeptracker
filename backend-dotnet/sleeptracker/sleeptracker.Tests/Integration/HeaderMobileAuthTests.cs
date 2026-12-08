// Issue #95 (Razor, HTML rendu) : sous 768 px, « Connexion » est l'action visible de la barre ; « Inscription » passe dans
// le menu replié. Issue #101 (React, lecture de AppHeader.tsx) : sous 576 px, « Connexion » et « Inscription » passent
// dans un menu burger ; au-delà, les deux boutons restent dans la barre.
using System.Text.RegularExpressions;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed class HeaderMobileAuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "frontend-react", "src")))
                return dir.FullName;
        throw new InvalidOperationException("Dossier frontend-react introuvable : lancer les tests depuis une copie complète du dépôt.");
    }

    private static string ClassOf(string html, string href)
    {
        var match = Regex.Match(html, "<a class=\"(?<c>[^\"]*)\" href=\"" + Regex.Escape(href) + "\"");
        Assert.True(match.Success, "Lien introuvable : " + href);
        return match.Groups["c"].Value;
    }

    [Fact]
    public async Task Razor_connexion_est_visible_sous_768px_et_inscription_est_dans_le_menu_replie()
    {
        var html = await factory.ClientFor(null).GetStringAsync("/");
        var header = Regex.Match(html, "<header.*?</header>", RegexOptions.Singleline).Value;

        // Barre : « Connexion » sans classe de masquage ; « Inscription » masquée sous md
        var login = ClassOf(header, "/Identity/Account/Login");
        Assert.DoesNotContain("d-none", login);
        var register = ClassOf(header, "/Identity/Account/Register");
        Assert.Contains("d-none", register);
        Assert.Contains("d-md-inline-flex", register);

        // Menu replié : « Inscription » en < md seulement, « Connexion » n'y est plus dupliquée
        var menu = Regex.Match(header, "id=\"st-nav\".*?</ul>", RegexOptions.Singleline).Value;
        var item = Regex.Match(menu, "<li class=\"nav-item d-md-none\">.*?</li>", RegexOptions.Singleline).Value;
        Assert.Contains("/Identity/Account/Register", item);
        Assert.Contains("Inscription", item);
        Assert.DoesNotContain("/Identity/Account/Login", menu);
    }

    [Fact]
    public void React_connexion_et_inscription_passent_dans_le_menu_burger_sous_576px()
    {
        var tsx = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "src", "shell", "AppHeader.tsx"));

        // Barre : les deux boutons à partir de 576 px seulement
        var login = Regex.Match(tsx, "<a className=\"(?<c>btn btn-st-ghost st-header__login[^\"]*)\"\\s+href=\\{'/Identity/Account/Login\\?ReturnUrl=");
        Assert.True(login.Success, "Lien « Connexion » de la barre introuvable");
        Assert.Contains("d-none d-sm-inline-flex", login.Groups["c"].Value);
        var register = Regex.Match(tsx, "<a className=\"(?<c>btn btn-st d-[^\"]*)\" href=\\{'/Identity/Account/Register\\?returnUrl=");
        Assert.True(register.Success, "Lien « Inscription » de la barre introuvable");
        Assert.Contains("d-none d-sm-inline-flex", register.Groups["c"].Value);

        // Sous 576 px : bouton burger accessible et panneau avec les deux accès, mêmes retours que la barre
        var burger = Regex.Match(tsx, "<div className=\"st-header__mobile-actions d-sm-none\">.*?</div>\\s*</div>", RegexOptions.Singleline).Value;
        Assert.Contains("aria-controls=\"st-header-mobile-auth\"", burger);
        Assert.Contains("aria-expanded={mobileMenuOpen}", burger);
        Assert.Contains("'/Identity/Account/Login?ReturnUrl=' + authReturn", burger);
        Assert.Contains("'/Identity/Account/Register?returnUrl=' + authReturn", burger);

        // La pilule de navigation ne contient plus d'entrée « Inscription »
        Assert.DoesNotContain("nav-item d-md-none", tsx);
    }
}
