// Services/Reports/IReportService.cs — page « Mes rapports » : demande, liste et téléchargement (cahier des charges 4.F).
// Toutes les lectures filtrent par userId : le rapport d'un autre utilisateur est « introuvable ».
using sleeptracker.DTOs.Reports;

namespace sleeptracker.Services.Reports;

public interface IReportService
{
    /// <summary>Solde, rapports de l'utilisateur (du plus récent au plus ancien) et rapport affiché.</summary>
    /// <param name="selectedId">Rapport à afficher ; null : le plus récent terminé.</param>
    Task<ReportsPageDto> GetPageAsync(string userId, int? selectedId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Crée un rapport en cours et met sa génération en file. Aucun crédit n'est débité ici : le crédit est réservé
    /// (solde moins les rapports en cours) puis débité seulement quand le PDF est prêt. Le texte est rédigé dans la
    /// langue de la requête (CurrentUICulture).
    /// </summary>
    Task<ReportRequestResult> RequestAsync(string userId, DateOnly? start, DateOnly? end, CancellationToken cancellationToken = default);

    /// <summary>
    /// Met en file l'envoi d'un rapport terminé à l'adresse du compte, dans la langue de la requête : courriel et PDF
    /// en pièce jointe (rendu dans cette langue, voir IReportPdfSource). Le rapport d'un autre utilisateur, ou en cours,
    /// est « introuvable ».
    /// </summary>
    Task<ReportEmailStatus> SendByEmailAsync(string userId, int reportId, CancellationToken cancellationToken = default);

    /// <summary>Vrai si prêt, faux si en cours, null si introuvable pour cet utilisateur.</summary>
    Task<bool?> IsReadyAsync(string userId, int reportId, CancellationToken cancellationToken = default);

    /// <summary>Comme <see cref="GetPdfAsync"/>, pour l'aperçu dans le navigateur : sans trace de téléchargement.</summary>
    Task<ReportFileDto?> GetPreviewPdfAsync(string userId, int reportId, CancellationToken cancellationToken = default);

    /// <summary>
    /// PDF d'un rapport terminé de l'utilisateur, rendu dans la langue de la requête (CurrentUICulture), sans crédit ;
    /// le fichier enregistré à la génération sert de repli. Null s'il n'existe pas, est en cours ou appartient à un autre.
    /// </summary>
    Task<ReportFileDto?> GetPdfAsync(string userId, int reportId, CancellationToken cancellationToken = default);
}
