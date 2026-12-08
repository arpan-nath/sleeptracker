// Services/Account/AccountService.cs — profil, export (JSON) et suppression du compte (EF Core, filtré par userId).
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Account;
using sleeptracker.DTOs.Common;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Account;

public sealed class AccountService(
    ApplicationDbContext db,
    ISleepScoreService scores,
    IReportStorage reportFiles,
    TimeProvider time,
    ILogger<AccountService> logger) : IAccountService
{
    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public async Task<ProfileDto?> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new ProfileDto(u.Email ?? "", u.DateOfBirth, u.Timezone, u.TargetSleepHours, u.Goal,
                u.UserPreference != null && u.UserPreference.PreferredLanguage != "" ? u.UserPreference.PreferredLanguage : "fr"))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<SaveResult<ProfileSaveStatus>> UpdateProfileAsync(string userId, UpdateProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var errors = Validate(command, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
        if (errors.Count > 0) return new(ProfileSaveStatus.InvalidInput, errors);

        var user = await db.Users.Include(u => u.UserPreference).SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return ProfileSaveStatus.NotFound;

        var targetChanged = user.TargetSleepHours != command.TargetSleepHours!.Value;
        user.DateOfBirth = command.DateOfBirth!.Value;
        user.Timezone = command.Timezone!;
        user.TargetSleepHours = command.TargetSleepHours.Value;
        user.Goal = command.Goal!.Trim();
        user.UpdatedAt = time.GetUtcNow().UtcDateTime;
        if (user.UserPreference is null)
            user.UserPreference = new UserPreference { UserId = userId, PreferredLanguage = command.PreferredLanguage!, AutomaticTheme = true };
        else
            user.UserPreference.PreferredLanguage = command.PreferredLanguage!;
        db.AuditLogs.Add(Audit(userId, AuditAction.UpdateProfile));
        await db.SaveChangesAsync(cancellationToken);

        // La durée est notée par rapport à l'objectif : les scores déjà enregistrés doivent suivre
        if (targetChanged)
        {
            var count = await scores.RecalculateAllAsync(userId, cancellationToken);
            logger.LogInformation("Objectif d'heures modifié : {Count} score(s) recalculé(s).", count);
        }
        return ProfileSaveStatus.Saved;
    }

    public async Task<PersonalDataFileDto?> ExportAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var user = await db.Users.AsNoTracking().Include(u => u.UserPreference).SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return null;

        var export = new
        {
            exportedAt = time.GetUtcNow().UtcDateTime,
            account = new
            {
                user.Email, user.UserName, user.DateOfBirth, user.Timezone, user.TargetSleepHours, user.Goal,
                user.CreatedAt, user.UpdatedAt, user.LastLoginAt, status = user.Status.ToString(),
                twoFactorEnabled = user.TwoFactorEnabled
            },
            // Plusieurs candidatures possibles depuis #65 (nouvelle candidature après un refus) : toutes, de la plus ancienne à la plus récente
            writerApplications = await db.WriterApplications.AsNoTracking().Where(a => a.UserId == userId)
                .OrderBy(a => a.SubmittedAt).ThenBy(a => a.Id)
                .Select(a => new { a.Motivation, status = a.Status.ToString(), a.SubmittedAt, a.DecidedAt, a.RejectionReason })
                .ToListAsync(cancellationToken),
            activityDays = await db.AccountActivityDays.AsNoTracking().Where(a => a.UserId == userId)
                .OrderBy(a => a.Date).Select(a => a.Date).ToListAsync(cancellationToken),
            preferences = user.UserPreference is { } p
                ? new { p.PreferredLanguage, theme = p.Theme.ToString(), p.AutomaticTheme }
                : null,
            weeklySummary = new { user.WeeklySummaryEmail, user.LastWeeklySummaryWeek },
            sleepEntries = await db.SleepEntries.AsNoTracking().Where(e => e.UserId == userId).OrderBy(e => e.Date)
                .Select(e => new { e.Date, e.Bedtime, e.WakeTime, e.SleepOnsetMinutes, e.Awakenings, e.QualityRating,
                    e.RefreshmentRating, e.Notes, e.CreatedAt })
                .ToListAsync(cancellationToken),
            habitEntries = await db.HabitEntries.AsNoTracking().Where(h => h.UserId == userId).OrderBy(h => h.Date)
                .Select(h => new { h.Date, h.CaffeineLastTime, h.AlcoholDrinks, h.ScreenMinutesBeforeBed, h.ExerciseMinutes,
                    h.StressLevel, h.NapMinutes, h.Notes })
                .ToListAsync(cancellationToken),
            // Expérience personnelle en cours ou la dernière (#56) ; null si l'utilisateur n'en a jamais commencé
            experiment = await db.UserExperiments.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { key = x.ExperimentKey, x.StartDate, x.StoppedOn, x.CreatedAt })
                .SingleOrDefaultAsync(cancellationToken),
            sleepScores = (await db.SleepScores.AsNoTracking().Where(s => s.UserId == userId).OrderBy(s => s.Date)
                    .ToListAsync(cancellationToken))
                .Select(s => new { s.Date, s.DurationScore, s.QualityScore, s.RoutineScore, s.TotalScore, s.HabitScore,
                    components = Parse(s.ComponentsJson) }),
            reports = (await db.Reports.AsNoTracking().Where(r => r.UserId == userId && r.PdfPath != null)
                    .OrderBy(r => r.CreatedAt).ToListAsync(cancellationToken))
                .Select(r => new { r.DateRangeStart, r.DateRangeEnd, r.CreatedAt,
                    scores = Parse(r.ScoresJson), recommendations = Parse(r.RecommendationsJson) }),
            creditTransactions = await db.CreditTransactions.AsNoTracking().Where(t => t.UserId == userId)
                .OrderBy(t => t.CreatedAt).ThenBy(t => t.Id)
                .Select(t => new { type = t.Type.ToString(), t.Amount, t.Balance, t.ReferenceId, t.CreatedAt })
                .ToListAsync(cancellationToken),
            referral = await db.Referrals.AsNoTracking().Where(r => r.ReferredUserId == userId)
                .Select(r => new { r.FirstEligibleDate, r.RewardedAt }).SingleOrDefaultAsync(cancellationToken),
            orders = await db.Orders.AsNoTracking().Where(o => o.UserId == userId).OrderBy(o => o.CreatedAt)
                .Select(o => new { o.StripeSessionId, o.AmountUsd, status = o.Status.ToString(), o.CreditsGranted, o.CreatedAt })
                .ToListAsync(cancellationToken),
            articleComments = await db.ArticleComments.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.CreatedAt)
                .Select(c => new { c.ArticleId, c.Content, c.CreatedAt }).ToListAsync(cancellationToken),
            articleLikes = await db.ArticleLikes.AsNoTracking().Where(l => l.UserId == userId).OrderBy(l => l.CreatedAt)
                .Select(l => new { l.ArticleId, l.CreatedAt }).ToListAsync(cancellationToken),
            equipmentComments = await db.EquipmentComments.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.CreatedAt)
                .Select(c => new { c.EquipmentId, c.Content, c.CreatedAt }).ToListAsync(cancellationToken),
            equipmentLikes = await db.EquipmentLikes.AsNoTracking().Where(l => l.UserId == userId).OrderBy(l => l.CreatedAt)
                .Select(l => new { l.EquipmentId, l.CreatedAt }).ToListAsync(cancellationToken),
            // Demandes d'assistance (#109) et leurs fils, sans le compte du membre du support qui a répondu
            supportRequests = await db.SupportRequests.AsNoTracking().Where(r => r.UserId == userId).OrderBy(r => r.CreatedAt)
                .Select(r => new
                {
                    topic = r.Topic.ToString(), status = r.Status.ToString(), r.ReportId, r.CreatedAt, r.ResolvedAt,
                    messages = r.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                        .Select(m => new { m.FromSupport, m.Body, m.CreatedAt }).ToList()
                })
                .ToListAsync(cancellationToken)
        };

        db.AuditLogs.Add(Audit(userId, AuditAction.ExportUserData));
        await db.SaveChangesAsync(cancellationToken);
        var day = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new PersonalDataFileDto(JsonSerializer.SerializeToUtf8Bytes(export, ExportJson), $"sleeptrack-mes-donnees-{day}.json");
    }

    public async Task<AccountDeletionStatus> DeleteAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        List<string> pdfs = [];
        var status = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
                if (user is null) return AccountDeletionStatus.NotFound;
                if (await db.UserRoles.AnyAsync(ur => ur.UserId == userId && db.Roles.Any(r => r.Id == ur.RoleId && AdminAccess.Roles.Contains(r.Name!)), cancellationToken))
                    return AccountDeletionStatus.AdministrativeAccount;
                if (await db.Articles.AnyAsync(a => a.AuthorUserId == userId, cancellationToken))
                    return AccountDeletionStatus.ArticleAuthor;

                pdfs = await db.Reports.Where(r => r.UserId == userId && r.PdfPath != null)
                    .Select(r => r.PdfPath!).ToListAsync(cancellationToken);

                // Gardés pour la comptabilité et l'historique, sans lien vers la personne
                await db.Orders.Where(o => o.UserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.UserId, (string?)null), cancellationToken);
                await db.CreditTransactions.Where(t => t.UserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.UserId, (string?)null), cancellationToken);
                await db.AuditLogs.Where(a => a.PerformedByUserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.PerformedByUserId, (string?)null), cancellationToken);
                await db.AuditLogs.Where(a => a.AffectedUserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.AffectedUserId, (string?)null), cancellationToken);

                await db.WriterApplications.Where(a => a.ReviewedByUserId == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.ReviewedByUserId, (string?)null), cancellationToken);

                await db.Referrals.Where(r => r.ReferrerUserId == userId).ExecuteDeleteAsync(cancellationToken);

                // La candidature et son CV privé sont supprimés en cascade avec le compte.
                // Nuits, habitudes, scores, rapports, préférences, commentaires, j'aime et données Identity : en cascade
                db.Users.Remove(user);
                db.AuditLogs.Add(new AuditLog
                {
                    Action = AuditAction.DeleteAccount, Category = AuditCategory.UserManagement,
                    CreatedAt = time.GetUtcNow().UtcDateTime
                });
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return AccountDeletionStatus.Deleted;
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        });

        if (status == AccountDeletionStatus.Deleted)
        {
            foreach (var pdf in pdfs)
            {
                try { reportFiles.Delete(pdf); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    logger.LogWarning(ex, "PDF d'un rapport non supprimé après la suppression d'un compte.");
                }
            }
            logger.LogInformation("Compte supprimé, {Count} PDF de rapports retirés.", pdfs.Count);
        }
        return status;
    }

    /// <summary>Mêmes règles qu'à l'inscription (RegistrationService), pour les mêmes champs.</summary>
    public static IReadOnlyList<FieldError> Validate(UpdateProfileCommand c, DateOnly today)
    {
        var errors = new List<FieldError>();
        void Check(bool valid, string field, string code, string message)
        { if (!valid) errors.Add(new(field, code, message)); }

        Check(c.DateOfBirth is not null, nameof(c.DateOfBirth), "required", "Enter your date of birth.");
        if (c.DateOfBirth is { } birth)
            Check(birth < today && birth >= new DateOnly(1900, 1, 1), nameof(c.DateOfBirth), "invalid_birth_date", "Enter a date of birth in the past.");
        Check(TimeZoneCatalog.IsKnown(c.Timezone), nameof(c.Timezone), "invalid_timezone", "Choose a time zone from the list.");
        Check(c.TargetSleepHours is { } hours && hours >= RegistrationRules.MinSleepHours
            && hours <= RegistrationRules.MaxSleepHours && hours % RegistrationRules.SleepHoursStep == 0,
            nameof(c.TargetSleepHours), "invalid_sleep_goal", "Choose your sleep goal, between 4 and 12 hours.");
        Check(!string.IsNullOrWhiteSpace(c.Goal), nameof(c.Goal), "required", "Describe your personal goal.");
        Check((c.Goal?.Trim().Length ?? 0) <= RegistrationRules.MaxGoalLength, nameof(c.Goal), "too_long", "Your goal cannot exceed 500 characters.");
        Check(c.PreferredLanguage is not null && AccountLanguages.All.Contains(c.PreferredLanguage),
            nameof(c.PreferredLanguage), "invalid_language", "Choose a language from the list.");
        return errors.AsReadOnly();
    }

    private AuditLog Audit(string userId, AuditAction action) => new()
    {
        PerformedByUserId = userId, AffectedUserId = userId, Action = action, Category = AuditCategory.UserManagement,
        CreatedAt = time.GetUtcNow().UtcDateTime
    };

    // Détail enregistré en JSON (score, rapport) : repris tel quel dans l'export, ou en texte s'il est illisible
    private static JsonNode? Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonNode.Parse(json); }
        catch (JsonException) { return JsonValue.Create(json); }
    }
}
