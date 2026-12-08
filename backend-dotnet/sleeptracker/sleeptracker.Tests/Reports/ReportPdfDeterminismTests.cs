// Le PDF d'un rapport est rendu à chaque lecture (issue #104) : deux lectures du même rapport doivent donner les mêmes
// octets, même à des secondes différentes (téléchargement, aperçu en ligne, ancienne adresse). La date du document
// vient donc du rapport, jamais de l'horloge au moment du rendu.
using sleeptracker.Services.Reports.Pdf;

namespace sleeptracker.Tests.Reports;

public class ReportPdfDeterminismTests
{
    private static ReportPdfModel Model(DateTime createdAt) => new()
    {
        Language = "fr",
        Brand = "SleepTrack",
        Title = "1 déc. 2026 – 7 déc. 2026",
        Meta = "Nuits analysées : 5",
        CreatedAt = createdAt,
        Kpis = [new("Score moyen", "72/100")],
        PartsTitle = "Détail du score",
        Parts = [new("Durée", "30/40", 0.75m, null)],
        PartsNote = "Note",
        NightsTitle = "Nuits",
        NightHeaders = ["Nuit", "Score"],
        NightRows = [["lun. 1 déc.", "72"]],
        AdviceTitle = "Conseils",
        AdviceSource = "Démonstration",
        Summary = "Résumé",
        Advice = [new("Conseil", "Texte")],
        Disclaimer = "Pas un diagnostic médical.",
        Footer = "SleepTrack",
    };

    [Fact]
    public async Task Deux_rendus_du_meme_rapport_a_des_secondes_differentes_donnent_les_memes_octets()
    {
        var renderer = new QuestPdfReportRenderer();
        var model = Model(new DateTime(2026, 12, 7, 21, 15, 0));

        var first = renderer.Render(model);
        await Task.Delay(TimeSpan.FromMilliseconds(1100));
        var second = renderer.Render(model);

        Assert.Equal(first, second);
    }

    [Fact]
    public void La_date_du_document_suit_celle_du_rapport()
    {
        var renderer = new QuestPdfReportRenderer();

        var a = renderer.Render(Model(new DateTime(2026, 12, 7, 21, 15, 0)));
        var b = renderer.Render(Model(new DateTime(2026, 12, 8, 9, 0, 0)));

        Assert.NotEqual(a, b);
    }
}
