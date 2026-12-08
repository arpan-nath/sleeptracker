// Services/Reports/ReportPdfSource.cs — PDF d'un rapport terminé dans la langue courante (issue #104), pour l'aperçu,
// le téléchargement (ReportService) et la pièce jointe du courriel (ReportMailer).
// Le PDF est rendu à la demande depuis Report.ScoresJson et le texte résolu pour la langue courante
// (ReportTextResolver), avec la date de la demande dans le fuseau du profil : même construction que la génération
// (ReportPdfBuilder). Aucun appel à l'IA, aucun crédit, aucune écriture.
// Repli : si les chiffres ou le texte enregistrés sont illisibles ou incomplets, ou si le rendu échoue, le fichier
// enregistré à la génération (Report.PdfPath, dans la langue de la demande) est servi tel quel.
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using sleeptracker.Data;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Reports.Pdf;

namespace sleeptracker.Services.Reports;

public interface IReportPdfSource
{
    /// <summary>
    /// PDF d'un rapport terminé de l'utilisateur, dans la culture courante (CurrentCulture et CurrentUICulture) ;
    /// null s'il n'existe pas, est en cours, appartient à un autre utilisateur, ou si rien ne peut être servi.
    /// </summary>
    Task<ReportFileDto?> ReadAsync(string userId, int reportId, CancellationToken cancellationToken = default);
}

public sealed class ReportPdfSource(
    ApplicationDbContext db,
    IReportPdfRenderer renderer,
    IReportStorage storage,
    IStringLocalizer<SharedResource> localizer,
    ILogger<ReportPdfSource> logger) : IReportPdfSource
{
    public async Task<ReportFileDto?> ReadAsync(string userId, int reportId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var report = await db.Reports.AsNoTracking()
            .Where(r => r.Id == reportId && r.UserId == userId && r.PdfPath != null)
            .Select(r => new { r.DateRangeStart, r.DateRangeEnd, r.CreatedAt, r.PdfPath, r.ScoresJson, r.RecommendationsJson, r.User.Timezone })
            .SingleOrDefaultAsync(cancellationToken);
        if (report is null) return null;

        var content = Render(reportId, report.ScoresJson, report.RecommendationsJson, report.CreatedAt, report.Timezone)
                      ?? await storage.ReadAsync(report.PdfPath!, cancellationToken);
        if (content is null)
        {
            logger.LogWarning("Fichier PDF absent pour le rapport {ReportId}.", reportId);
            return null;
        }
        return new ReportFileDto(content, ReportText.FileName(report.DateRangeStart, report.DateRangeEnd));
    }

    /// <summary>PDF rendu dans la culture courante ; null pour servir le fichier enregistré.</summary>
    private byte[]? Render(int reportId, string scoresJson, string recommendationsJson, DateTime createdAt, string? timezone)
    {
        ReportScoresDto? scores;
        StoredReportText? stored;
        try
        {
            scores = JsonSerializer.Deserialize<ReportScoresDto>(scoresJson, ReportJson.Options);
            stored = JsonSerializer.Deserialize<StoredReportText>(recommendationsJson, ReportJson.Options);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Contenu illisible pour le rapport {ReportId} : PDF enregistré servi.", reportId);
            return null;
        }
        // « {} » se lit sans erreur, mais en chiffres vides : un rapport terminé a toujours au moins une nuit
        if (scores is not { Nights: > 0, NightList.Count: > 0 } || stored is null)
        {
            logger.LogWarning("Chiffres incomplets pour le rapport {ReportId} : PDF enregistré servi.", reportId);
            return null;
        }

        try
        {
            var text = ReportTextResolver.Resolve(localizer, stored, scores);
            if (!text.IsValid())
            {
                logger.LogWarning("Texte incomplet pour le rapport {ReportId} : PDF enregistré servi.", reportId);
                return null;
            }
            var created = ReportTime.ToLocal(createdAt, ReportTime.Zone(timezone));
            return renderer.Render(ReportPdfBuilder.Build(localizer, scores, text, created));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "PDF du rapport {ReportId} non rendu dans la langue courante : PDF enregistré servi.", reportId);
            return null;
        }
    }
}
