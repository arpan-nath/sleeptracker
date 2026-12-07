// Issue #95 : sous 768 px, « Connexion » est l'action visible de la barre ; « Inscription » passe dans le menu replié.
// À partir de 768 px, les deux boutons restent visibles comme avant. Razor : HTML rendu ; React : lecture de AppHeader.tsx.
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
    public void React_connexion_est_visible_sous_768px_et_inscription_est_dans_la_navigation()
    {
        var tsx = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "src", "shell", "AppHeader.tsx"));

        var login = Regex.Match(tsx, "<a className=\"(?<c>[^\"]*)\"\\s+href=\\{'/Identity/Account/Login\\?ReturnUrl=");
        Assert.True(login.Success, "Lien « Connexion » introuvable");
        Assert.DoesNotContain("d-none", login.Groups["c"].Value);

        var register = Regex.Match(tsx, "<a className=\"(?<c>[^\"]*)\" href=\\{'/Identity/Account/Register\\?returnUrl=");
        Assert.True(register.Success, "Lien « Inscription » introuvable");
        Assert.Contains("d-none d-md-inline-flex", register.Groups["c"].Value);

        // Entrée « Inscription » dans la navigation, sous md seulement, avec le même returnUrl
        var item = Regex.Match(tsx, "<li className=\"nav-item d-md-none\".*?</li>", RegexOptions.Singleline).Value;
        Assert.Contains("/Identity/Account/Register?returnUrl=", item);
        Assert.Contains("t('Sign up')", item);
    }
}
