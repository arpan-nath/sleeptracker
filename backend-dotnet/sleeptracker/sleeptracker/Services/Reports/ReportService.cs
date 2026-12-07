using sleeptracker.Enums;
// Services/Reports/ReportService.cs — demande, liste et téléchargement des rapports (EF Core, filtré par userId).
// Un rapport est « en cours » tant que Report.PdfPath est vide. Son crédit est réservé (le solde utilisable est le
// solde moins les rapports en cours), puis débité par ReportGenerator quand le PDF est prêt.
// Le texte d'un rapport est servi dans la langue courante (ReportTextResolver, issue #104).
using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using sleeptracker.Data;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Reports;
using sleeptracker.Models;
using sleeptracker.Services.Background;
using sleeptracker.Services.Email;
using sleeptracker.Services.Reports.Ai;

namespace sleeptracker.Services.Reports;

public sealed class ReportService(
    ApplicationDbContext db,
    IUserClock userClock,
    IAiReportWriter writer,
    IReportStorage storage,
    IBackgroundTaskQueue queue,
    IEmailSender email,
    IStringLocalizer<SharedResource> localizer,
    TimeProvider time,
    ILogger<ReportService> logger) : IReportService
{
    public const string TaskName = "report-pdf";
    public const string EmailTaskName = "report-email";

    public async Task<ReportsPageDto> GetPageAsync(string userId, int? selectedId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var account = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.Timezone, u.Email, u.WeeklySummaryEmail })
            .SingleOrDefaultAsync(cancellationToken);
        var zone = ReportTime.Zone(account?.Timezone);
        var balance = await BalanceAsync(userId, cancellationToken);

        var rows = await db.Reports.AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Select(r => new { r.Id, r.DateRangeStart, r.DateRangeEnd, r.CreatedAt, r.PdfPath, r.ScoresJson, r.RecommendationsJson })
            .ToListAsync(cancellationToken);

        var reports = new List<ReportListItemDto>(rows.Count);
        ReportDetailDto? selected = null;
        foreach (var row in rows)
        {
            var created = ReportTime.ToLocal(row.CreatedAt, zone);
            if (row.PdfPath is null)
            {
                reports.Add(new ReportListItemDto(row.Id, row.DateRangeStart, row.DateRangeEnd, created, true, null, null));
                continue;
            }
            var scores = Read<ReportScoresDto>(row.ScoresJson, row.Id);
            reports.Add(new ReportListItemDto(row.Id, row.DateRangeStart, row.DateRangeEnd, created, false, scores?.Nights, scores?.AverageScore));
            if (selected is null && scores is not null && (selectedId is null || selectedId == row.Id)
                && Read<StoredReportText>(row.RecommendationsJson, row.Id) is { } text)
                selected = new ReportDetailDto(row.Id, created, scores, ReportTextResolver.Resolve(localizer, text, scores));
        }

        var pending = reports.Count(r => r.IsPending);
        return new ReportsPageDto
        {
            CreditBalance = balance,
            AvailableCredits = Math.Max(0, balance - pending),
            Today = await userClock.GetTodayAsync(userId, cancellationToken),
            LastNightDate = await db.SleepEntries.AsNoTracking().Where(e => e.UserId == userId)
                .MaxAsync(e => (DateOnly?)e.Date, cancellationToken),
            GenerationAvailable = writer.IsAvailable,
            EmailAvailable = email.IsEnabled && !string.IsNullOrWhiteSpace(account?.Email),
            MaskedEmail = EmailMask.Mask(account?.Email),
            WeeklySummarySubscribed = account?.Email is not null
                && string.Equals(account.Email, account.WeeklySummaryEmail, StringComparison.OrdinalIgnoreCase),
            Reports = reports,
            Selected = selected
        };
    }

    public async Task<ReportRequestResult> RequestAsync(string userId, DateOnly? start, DateOnly? end, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        if (!writer.IsAvailable) return ReportRequestStatus.Unavailable;

        var errors = Validate(start, end, await userClock.GetTodayAsync(userId, cancellationToken));
        if (errors.Count > 0) return new ReportRequestResult(ReportRequestStatus.InvalidRange, null, errors);
        var from = start!.Value;
        var to = end!.Value;

        if (!await db.SleepEntries.AnyAsync(e => e.UserId == userId && e.Date >= from && e.Date <= to, cancellationToken))
            return ReportRequestStatus.NoNights;

        var culture = CultureInfo.CurrentUICulture.Name;
        var created = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // Sérialisable : deux demandes simultanées (double clic, deux onglets) ne peuvent pas réserver le même crédit
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            try
            {
                var pending = await db.Reports.Where(r => r.UserId == userId && r.PdfPath == null)
                    .Select(r => new { r.DateRangeStart, r.DateRangeEnd }).ToListAsync(cancellationToken);
                if (pending.Any(p => p.DateRangeStart == from && p.DateRangeEnd == to))
                    return (ReportRequestResult)ReportRequestStatus.AlreadyPending;
                if (await BalanceAsync(userId, cancellationToken) - pending.Count < 1)
                    return (ReportRequestResult)ReportRequestStatus.InsufficientCredits;

                var report = new Report
                {
                    UserId = userId, DateRangeStart = from, DateRangeEnd = to,
                    CreatedAt = time.GetUtcNow().UtcDateTime
                };
                db.Reports.Add(report);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new ReportRequestResult(ReportRequestStatus.Queued, report.Id, []);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        });
        if (created.ReportId is not { } reportId) return created;

        try
        {
            await queue.EnqueueAsync(TaskName,
                (services, ct) => services.GetRequiredService<IReportGenerator>().GenerateAsync(reportId, culture, ct),
                cancellationToken);
        }
        catch (Exception ex)
        {
            // Rien n'a été débité : on retire le rapport en cours pour libérer la réservation
            logger.LogError(ex, "Rapport {ReportId} non mis en file : demande annulée, aucun crédit utilisé.", reportId);
            await db.Reports.Where(r => r.Id == reportId && r.PdfPath == null).ExecuteDeleteAsync(CancellationToken.None);
            throw;
        }
        return created;
    }

    public async Task<ReportEmailStatus> SendByEmailAsync(string userId, int reportId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        if (!await db.Reports.AnyAsync(r => r.Id == reportId && r.UserId == userId && r.PdfPath != null, cancellationToken))
            return ReportEmailStatus.NotFound;
        if (!email.IsEnabled) return ReportEmailStatus.Unavailable;

        var culture = CultureInfo.CurrentUICulture.Name;
        await queue.EnqueueAsync(EmailTaskName,
            (services, ct) => services.GetRequiredService<IReportMailer>().SendAsync(userId, reportId, culture, ct),
            cancellationToken);
        return ReportEmailStatus.Queued;
    }

    public Task<bool?> IsReadyAsync(string userId, int reportId, CancellationToken cancellationToken = default) =>
        db.Reports.AsNoTracking().Where(r => r.Id == reportId && r.UserId == userId)
            .Select(r => (bool?)(r.PdfPath != null)).SingleOrDefaultAsync(cancellationToken);

    public Task<ReportFileDto?> GetPreviewPdfAsync(string userId, int reportId, CancellationToken cancellationToken = default) =>
        ReadPdfAsync(userId, reportId, auditDownload: false, cancellationToken);

    public Task<ReportFileDto?> GetPdfAsync(string userId, int reportId, CancellationToken cancellationToken = default) =>
        ReadPdfAsync(userId, reportId, auditDownload: true, cancellationToken);

    private async Task<ReportFileDto?> ReadPdfAsync(
        string userId, int reportId, bool auditDownload, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var report = await db.Reports.AsNoTracking()
            .Where(r => r.Id == reportId && r.UserId == userId && r.PdfPath != null)
            .Select(r => new { r.DateRangeStart, r.DateRangeEnd, r.PdfPath })
            .SingleOrDefaultAsync(cancellationToken);
        if (report is null) return null;

        var content = await storage.ReadAsync(report.PdfPath!, cancellationToken);
        if (content is null)
        {
            logger.LogWarning("Fichier PDF absent pour le rapport {ReportId}.", reportId);
            return null;
        }
        if (auditDownload)
        {
            AuditTrail.Add(db, userId, AuditAction.DownloadReport, AuditCategory.Report, new { ReportId = reportId }, time.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(cancellationToken);
        }
        return new ReportFileDto(content, ReportText.FileName(report.DateRangeStart, report.DateRangeEnd));
    }

    /// <summary>Règles de la plage : dates présentes, début ≤ fin, fin pas dans le futur, au plus 90 jours.</summary>
    public static IReadOnlyList<FieldError> Validate(DateOnly? start, DateOnly? end, DateOnly today)
    {
        var errors = new List<FieldError>();
        if (start is null) errors.Add(new("DateRangeStart", "required", "Choose a start date and an end date."));
        if (end is null) errors.Add(new("DateRangeEnd", "required", "Choose a start date and an end date."));
        if (errors.Count > 0) return errors;

        if (end > today) errors.Add(new("DateRangeEnd", "future", "The end date cannot be in the future."));
        if (start > end) errors.Add(new("DateRangeStart", "order", "The start date must be on or before the end date."));
        else if (end!.Value.DayNumber - start!.Value.DayNumber + 1 > ReportOptions.MaxRangeDays)
            errors.Add(new("DateRangeStart", "too_long", "A report covers at most 90 days."));
        return errors;
    }

    // Même convention que le tableau de bord et les crédits : dernier solde enregistré, départagé par Id
    private async Task<int> BalanceAsync(string userId, CancellationToken cancellationToken) =>
        await CreditBalance.OfAsync(db, userId, cancellationToken);

    private T? Read<T>(string json, int reportId) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, ReportJson.Options);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Contenu illisible pour le rapport {ReportId}.", reportId);
            return null;
        }
    }
}
