// Services/Reports/Ai/UnavailableAiReportWriter.cs — aucun fournisseur d'IA configuré (hors développement et tests) :
// les rapports sont refusés avant tout débit, avec un message dans la page.
using sleeptracker.DTOs.Reports;

namespace sleeptracker.Services.Reports.Ai;

public sealed class UnavailableAiReportWriter : IAiReportWriter
{
    public bool IsAvailable => false;

    public Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Aucun fournisseur d'IA n'est configuré pour les rapports (voir documentation/rapports.md).");
}
