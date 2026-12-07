// Issue #99 : le verre du tableau de bord (.st-glass) ne doit pas atteindre l'accueil React, dont la section porte
// aussi la classe .st-night (partagée avec la page Razor). Les lignes de nuits du tableau de bord sont dans .st-nights.
using System.Text.RegularExpressions;

namespace sleeptracker.Tests.Integration;

public sealed class GlassAccueilTests
{
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "frontend-react", "src")))
                return dir.FullName;
        throw new InvalidOperationException("Dossier frontend-react introuvable.");
    }

    [Fact]
    public void Les_regles_de_fond_des_liens_st_night_sont_limitees_aux_lignes_du_tableau_de_bord()
    {
        var css = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "src", "glass", "glass.css"));
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);

        // Tout sélecteur visant « .st-night a » doit passer par .st-nights (liste du tableau de bord).
        var fautifs = Regex.Matches(css, @"[^{}]*\{", RegexOptions.Singleline)
            .Select(m => m.Value)
            .Where(sel => Regex.IsMatch(sel, @"(?<!\.st-nights )\.st-night a\b"))
            .ToList();

        Assert.True(fautifs.Count == 0,
            "Sélecteur(s) .st-night a non restreint(s) à .st-nights, donc applicables à l'accueil : " + string.Join(" | ", fautifs.Select(f => f.Trim())));
    }
}
