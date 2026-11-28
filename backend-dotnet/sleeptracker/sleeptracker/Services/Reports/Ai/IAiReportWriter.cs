// Services/Reports/Ai/IAiReportWriter.cs — rédaction du résumé et des recommandations d'un rapport (cahier des
// charges 4.I). Le rédacteur reçoit seulement des chiffres déjà calculés par l'app : jamais le nom, le courriel ni
// les notes de l'utilisateur, et il ne calcule jamais le Score de Sommeil.
// Le fournisseur d'IA reste à choisir (issue #51) : en attendant, DemoAiReportWriter (développement et tests) ou
// UnavailableAiReportWriter (ailleurs). Un vrai fournisseur ajoutera sa propre implémentation de cette interface.
using sleeptracker.DTOs.Reports;

namespace sleeptracker.Services.Reports.Ai;

public interface IAiReportWriter
{
    /// <summary>Faux si aucun fournisseur n'est configuré : la demande de rapport est alors refusée sans débit.</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Texte dans la langue de <see cref="System.Globalization.CultureInfo.CurrentUICulture"/>.
    /// Une exception ou une réponse invalide (<see cref="ReportRecommendationsDto.IsValid"/>) fait échouer le rapport,
    /// sans débit.
    /// </summary>
    Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default);
}
