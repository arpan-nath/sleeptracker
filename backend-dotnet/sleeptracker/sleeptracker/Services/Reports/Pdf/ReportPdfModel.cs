// Services/Reports/Pdf/ReportPdfModel.cs — contenu du PDF, déjà traduit et mis en forme par ReportGenerator.
// Le moteur PDF ne fait que la mise en page : aucun calcul ni aucune traduction de son côté.
namespace sleeptracker.Services.Reports.Pdf;

public sealed record ReportPdfModel
{
    public required string Language { get; init; }
    public required string Brand { get; init; }
    public required string Title { get; init; }
    public required string Meta { get; init; }
    public required IReadOnlyList<ReportPdfKpi> Kpis { get; init; }
    public required string PartsTitle { get; init; }
    public required IReadOnlyList<ReportPdfPart> Parts { get; init; }
    public required string PartsNote { get; init; }
    public required string NightsTitle { get; init; }
    public required IReadOnlyList<string> NightHeaders { get; init; }
    public required IReadOnlyList<IReadOnlyList<string>> NightRows { get; init; }
    public required string AdviceTitle { get; init; }
    public required string AdviceSource { get; init; }
    public required string Summary { get; init; }
    public required IReadOnlyList<ReportPdfAdvice> Advice { get; init; }
    public required string Disclaimer { get; init; }
    /// <summary>Texte du pied de page avant « page / total ».</summary>
    public required string Footer { get; init; }
}

public sealed record ReportPdfKpi(string Label, string Value);

/// <param name="Ratio">Part du maximum (0 à 1) pour la jauge ; null quand la composante n'a pas de score.</param>
public sealed record ReportPdfPart(string Label, string Value, decimal? Ratio, string? Detail);

public sealed record ReportPdfAdvice(string Title, string Text);
