// Journal d'audit (issues #93 et #94) : le CSS de page est partagé entre Razor et React ; en React, l'ordre d'injection
// des feuilles (enfant avant parent) n'est pas garanti, donc les règles ne doivent pas dépendre de l'ordre de chargement.
using System.Text.RegularExpressions;

namespace sleeptracker.Tests.Integration;

public sealed class AuditCssTests
{
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "frontend-react", "src")))
                return dir.FullName;
        throw new InvalidOperationException("Dossier frontend-react introuvable : lancer les tests depuis une copie complète du dépôt.");
    }

    private static string Css(string name) => File.ReadAllText(Path.Combine(RepositoryRoot(),
        "backend-dotnet", "sleeptracker", "sleeptracker", "wwwroot", "css", "pages", name));

    [Fact]
    public void La_recherche_de_l_audit_l_emporte_sur_admin_css_quel_que_soit_l_ordre_de_chargement()
    {
        // admin.css : « .st-admin__search { flex: 1 1 16rem } » (spécificité 0,1,0). En colonne, la base de 16rem
        // s'appliquerait à la hauteur ; la règle de l'audit doit donc avoir une spécificité supérieure (0,2,0).
        Assert.Matches(@"\.st-admin__search\s*\{[^}]*flex:\s*1 1 16rem", Css("admin.css"));
        var audit = Css("admin-audit.css");
        Assert.Matches(@"(?m)^\.st-audit \.st-audit__search\s*\{[^}]*flex:\s*0 0 auto", audit);
        Assert.DoesNotMatch(@"(?m)^\.st-audit__search\s*\{", audit);
    }
}
