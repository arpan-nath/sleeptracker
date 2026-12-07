// Tableau du journal d'audit (issue #93) : le CSS est partagé entre Razor et React ; les colonnes ne doivent jamais se chevaucher
// et les courriels se coupent après l'arobase, pas lettre par lettre.
namespace sleeptracker.Tests.Integration;

public sealed class AuditTableLayoutTests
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

    private static string Between(string text, string start) => text[text.IndexOf(start, StringComparison.Ordinal)..];

    [Fact]
    public void Le_tableau_d_audit_n_utilise_plus_de_colonnes_fixes_et_defile_dans_la_carte()
    {
        var audit = Css("admin-audit.css");
        // Colonnes fixes en pourcentage : les pastilles et courriels débordaient sur les colonnes voisines
        Assert.DoesNotContain("table-layout: fixed", audit);
        Assert.DoesNotMatch(@"\.st-audit__table th:nth-child\(\d\)[^{]*\{\s*width:\s*\d+%", audit);
        // Mise en page automatique avec largeur minimale dès 768 px : aucun chevauchement, défilement dans la carte
        var desktop = Between(audit, "@media (min-width: 768px)");
        Assert.Matches(@"\.st-admin__table\.st-audit__table\s*\{[^}]*table-layout:\s*auto[^}]*min-width:\s*\d+rem", desktop);
        Assert.Matches(@"\.st-admin__card\s*\{[^}]*overflow-x:\s*auto", Css("admin.css"));
    }

    [Fact]
    public void Les_courriels_et_details_ne_se_coupent_plus_n_importe_ou()
    {
        var audit = Css("admin-audit.css");
        Assert.DoesNotContain("overflow-wrap: anywhere", audit);
        Assert.Matches(@"\.st-audit__link\s*\{[^}]*overflow-wrap:\s*break-word", audit);
        Assert.Matches(@"\.st-audit__details\s*\{[^}]*overflow-wrap:\s*break-word", audit);
    }

    [Fact]
    public void Le_tableau_React_coupe_les_courriels_apres_l_arobase()
    {
        var table = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "src", "admin", "AuditTable.tsx"));
        Assert.Contains("<wbr />", table);
        Assert.Contains("indexOf('@')", table);
    }

    [Fact]
    public void L_aide_Razor_insere_un_point_de_coupure_apres_l_arobase_et_encode_le_reste()
    {
        Assert.Equal("jean@<wbr>exemple.local", sleeptracker.Services.AdminAuditFormatter.BreakableEmail("jean@exemple.local").ToString());
        Assert.Equal("&lt;b&gt;@<wbr>x.test", sleeptracker.Services.AdminAuditFormatter.BreakableEmail("<b>@x.test").ToString());
        Assert.Equal("sans-arobase", sleeptracker.Services.AdminAuditFormatter.BreakableEmail("sans-arobase").ToString());
    }
}
