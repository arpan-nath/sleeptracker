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

    // Contenu de tous les blocs « @media <requête> { … } » de la feuille (accolades équilibrées)
    private static string Media(string css, string query)
    {
        var blocks = new System.Text.StringBuilder();
        var header = "@media (" + query + ") {";
        for (var at = css.IndexOf(header, StringComparison.Ordinal); at >= 0; at = css.IndexOf(header, at + 1, StringComparison.Ordinal))
        {
            var depth = 1;
            var end = at + header.Length;
            for (; depth > 0; end++)
                depth += css[end] == '{' ? 1 : css[end] == '}' ? -1 : 0;
            blocks.AppendLine(css[(at + header.Length)..(end - 1)]);
        }
        return blocks.ToString();
    }

    [Fact]
    public void Le_tableau_d_audit_tient_dans_sa_carte_sans_largeur_minimale()
    {
        var audit = Css("admin-audit.css");
        // Colonnes fixes en pourcentage : les pastilles et courriels débordaient sur les colonnes voisines
        Assert.DoesNotContain("table-layout: fixed", audit);
        Assert.DoesNotMatch(@"\.st-audit__table th:nth-child\(\d\)[^{]*\{\s*width:\s*\d+%", audit);
        // Une largeur minimale (62rem) dépassait la carte (934 px à 1280 px) et imposait un défilement horizontal
        Assert.DoesNotMatch(@"\.st-audit__table\s*\{[^}]*min-width", audit);
        var wide = Media(audit, "min-width: 1280px");
        Assert.Matches(@"\.st-admin__table\.st-audit__table\s*\{[^}]*table-layout:\s*auto;[^}]*font-size:\s*\.875rem", wide);
        Assert.Matches(@"\.st-audit__table th,[^{]*\.st-audit__table td\s*\{[^}]*padding:\s*\.75rem \.5rem", wide);
        // La première colonne garde 1rem à gauche, comme les lignes empilées : le texte ne colle pas au bord de la carte
        Assert.Matches(@"\.st-audit__table th:first-child,[^{]*\.st-audit__table td:first-child\s*\{[^}]*padding-inline-start:\s*1rem", wide);
    }

    [Fact]
    public void Sous_1280_px_le_tableau_d_audit_est_empile_avec_ses_etiquettes()
    {
        var audit = Css("admin-audit.css");
        // De 768 à 1279 px la carte ne contient pas toujours les 7 colonnes : même affichage que sur téléphone
        var stacked = Media(audit, "max-width: 1279.98px");
        Assert.Matches(@"\.st-audit__table thead\s*\{[^}]*clip-path:\s*inset\(50%\)", stacked);
        Assert.Matches(@"\.st-audit__table tr\s*\{[^}]*display:\s*flex;[^}]*flex-wrap:\s*wrap", stacked);
        Assert.Matches(@"\.st-audit__table tr::after\s*\{[^}]*flex-basis:\s*100%", stacked);
        Assert.Matches(@"\.st-audit__table td:nth-child\(n\+4\)\s*\{[^}]*flex-basis:\s*100%", stacked);
        // admin.css masque les étiquettes dès 768 px : la vue empilée doit les réafficher
        Assert.Matches(@"\.st-audit__table \.st-admin__mlabel\s*\{[^}]*position:\s*static;[^}]*clip-path:\s*none", stacked);
        // Aucune règle de mise en colonnes ne s'applique entre 768 et 1279 px
        Assert.DoesNotContain("st-audit__table", Media(audit, "min-width: 768px"));
    }

    [Fact]
    public void Les_courriels_et_details_ne_forcent_jamais_la_largeur_d_un_tableau()
    {
        var audit = Css("admin-audit.css");
        // Par défaut (dont l'historique d'une fiche de compte, sans .st-audit__table) : « break-word » ne réduit pas
        // la largeur minimale d'une colonne, un long courriel y imposait un défilement horizontal
        Assert.Matches(@"\.st-audit__link\s*\{[^}]*overflow-wrap:\s*anywhere", audit);
        Assert.Matches(@"\.st-audit__details\s*\{[^}]*overflow-wrap:\s*anywhere", audit);
        // Tableau d'audit en colonnes : largeur plancher pour ne pas s'écraser lettre par lettre
        var wide = Media(audit, "min-width: 1280px");
        Assert.Matches(@"\.st-audit__table \.st-audit__link,[^{]*\.st-audit__details\s*\{[^}]*display:\s*inline-block", wide);
        Assert.Matches(@"\.st-audit__table \.st-audit__link\s*\{[^}]*min-width:\s*7rem", wide);
        Assert.Matches(@"\.st-audit__table \.st-audit__details\s*\{[^}]*min-width:\s*6rem", wide);
        // « Système » et « Compte supprimé » héritent de « anywhere » (admin.css) et s'écraseraient de la même façon
        Assert.Matches(@"\.st-audit__table \.st-admin__sub\s*\{[^}]*overflow-wrap:\s*break-word", wide);
    }

    [Fact]
    public void Le_seuil_des_colonnes_laisse_assez_de_place_a_la_carte_React()
    {
        // glass.css élargit la marge du conteneur React : la carte y est plus étroite qu'en Razor
        var glass = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "src", "glass", "glass.css"));
        int Pixels(string pattern) => int.Parse(System.Text.RegularExpressions.Regex.Match(glass, pattern).Groups[1].Value);
        var padding = Pixels(@"--st-pane-inset:\s*(\d+)px") + Pixels(@"padding-inline:\s*calc\(var\(--st-pane-inset\) \+ (\d+)px\)");
        var breakpoint = int.Parse(System.Text.RegularExpressions.Regex.Match(Css("admin-audit.css"),
            @"@media \(min-width: (\d+)px\) \{\s*\.st-admin__table\.st-audit__table").Groups[1].Value);
        // Barre de défilement de 15 px, rangée g-4 (+24 px), col-lg-9, puis gouttière (24 px) et bordures (2 px)
        var card = 0.75 * (breakpoint - 15 - 2 * padding + 24) - 26;
        Assert.True(card >= 862, $"Carte React de {card} px au seuil de {breakpoint} px : les 7 colonnes en demandent 862.");
    }

    [Fact]
    public void L_historique_d_un_compte_suit_la_mise_en_page_du_journal_sans_couper_les_mots()
    {
        // Sans .st-audit__table, le tableau restait en colonnes dès 768 px et coupait « Connexi / on »
        var table = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "src", "admin", "AuditTable.tsx"));
        Assert.Contains("forAccount ? \"st-admin__table st-audit__table st-audit__table--account\" : \"st-admin__table st-audit__table\"", table);
        var audit = Css("admin-audit.css");
        Assert.Matches(@"\.st-admin__table\.st-audit__table \.st-admin__name\s*\{[^}]*overflow-wrap:\s*normal", audit);
        // « Détails » hérite de « anywhere » : sur cette fiche, un mot ne se coupe que s'il dépasse une ligne entière
        Assert.Matches(@"\.st-audit__table--account \.st-audit__details\s*\{[^}]*overflow-wrap:\s*break-word", audit);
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
