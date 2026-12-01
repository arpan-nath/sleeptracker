using sleeptracker.Enums;
// Services/Reports/ReportMailer.cs — envoi d'un rapport terminé par courriel (tâche « report-email », issue #35).
// Seulement à l'adresse du compte, avec le PDF en pièce jointe, dans la langue de la demande. Un échec d'envoi est
// journalisé avec l'identifiant du rapport, sans l'adresse.
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using sleeptracker.Data;
using sleeptracker.DTOs.Email;
using sleeptracker.Services.Email;

namespace sleeptracker.Services.Reports;

public interface IReportMailer
{
    /// <param name="culture">Langue de la demande (fr, en, es) : objet et texte du courriel.</param>
    Task SendAsync(string userId, int reportId, string culture, CancellationToken cancellationToken = default);
}

public sealed class ReportMailer(
    ApplicationDbContext db,
    IReportStorage storage,
    IEmailSender sender,
    IStringLocalizer<SharedResource> localizer,
    ILogger<ReportMailer> logger) : IReportMailer
{
    public async Task SendAsync(string userId, int reportId, string culture, CancellationToken cancellationToken = default)
    {
        // Le rapport doit être terminé et appartenir à l'utilisateur ; l'adresse vient toujours de son compte
        var report = await db.Reports.AsNoTracking()
            .Where(r => r.Id == reportId && r.UserId == userId && r.PdfPath != null)
            .Select(r => new { r.DateRangeStart, r.DateRangeEnd, r.PdfPath, r.User.Email })
            .SingleOrDefaultAsync(cancellationToken);
        if (report is null || string.IsNullOrWhiteSpace(report.Email))
        {
            logger.LogWarning("Rapport {ReportId} introuvable ou compte sans adresse : courriel non envoyé.", reportId);
            return;
        }
        var pdf = await storage.ReadAsync(report.PdfPath!, cancellationToken);
        if (pdf is null)
        {
            logger.LogError("Fichier PDF absent pour le rapport {ReportId} : courriel non envoyé.", reportId);
            return;
        }

        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            var range = ReportText.Range(localizer, report.DateRangeStart, report.DateRangeEnd);
            var fileName = string.Create(CultureInfo.InvariantCulture,
                $"sleeptrack-report-{report.DateRangeStart:yyyy-MM-dd}-{report.DateRangeEnd:yyyy-MM-dd}.pdf");
            var message = new EmailMessage(
                report.Email,
                localizer["Your SleepTrack sleep report: {0}", range],
                string.Join("\n\n",
                    localizer["Hello,"].Value,
                    localizer["Your sleep report ({0}) is attached as a PDF.", range].Value,
                    localizer["SleepTrack provides tracking and information, never a medical diagnosis."].Value,
                    localizer["You received this email because you asked for it from the My reports page."].Value),
                Attachments: [new EmailAttachment(fileName, "application/pdf", pdf)]);

            var status = await sender.SendAsync(message, cancellationToken);
            if (status == EmailSendStatus.Sent)
            {
                AuditTrail.Add(db, userId, AuditAction.SendReportByEmail, AuditCategory.Report, new { ReportId = reportId });
                try { await db.SaveChangesAsync(cancellationToken); }
                catch (Exception ex) when (ex is DbUpdateException or System.Data.Common.DbException or OperationCanceledException)
                {
                    // Le courriel est déjà envoyé : un échec de trace ne doit pas provoquer un nouvel envoi.
                    db.ChangeTracker.Clear();
                    logger.LogWarning("Rapport {ReportId} envoyé, mais trace d’audit indisponible ({Type}).", reportId, ex.GetType().Name);
                }
                logger.LogInformation("Rapport {ReportId} envoyé par courriel.", reportId);
            }
            else
                logger.LogError("Rapport {ReportId} non envoyé par courriel : {Status}.", reportId, status);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }
}
