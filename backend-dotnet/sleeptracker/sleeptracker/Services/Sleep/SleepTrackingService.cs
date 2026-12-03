using sleeptracker.DTOs.Common;
// Services/Sleep/SleepTrackingService.cs — suivi du sommeil avec EF Core (remplace FakeSleepTrackingService).
// Toutes les requêtes filtrent par userId : la nuit d'un autre utilisateur est « introuvable ».
using sleeptracker.Services.Validation;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services;

public class SleepTrackingService(
    ApplicationDbContext db,
    IUserClock userClock,
    ISleepDataChangeHandler changes,
    ILogger<SleepTrackingService> logger) : ISleepTrackingService
{
    // Violation d'un index unique SQL Server (UserId + Date)
    private static readonly int[] UniqueViolationNumbers = [2601, 2627];

    public async Task<IReadOnlyList<SleepEntryDto>> GetEntriesAsync(string userId, CancellationToken cancellationToken = default)
    {
        var rows = await WithScore(userId, db.SleepEntries.AsNoTracking()
                .Where(e => e.UserId == userId)
                .OrderByDescending(e => e.Date))
            .ToListAsync(cancellationToken);
        var zone = await EntryTime.ProfileZoneAsync(db, userId, cancellationToken);
        return rows.Select(r => ToDto(r.Entry, r.TotalScore, zone)).ToList();
    }

    public async Task<EntryHistory<SleepEntryDto>> GetHistoryAsync(string userId, int page, CancellationToken cancellationToken = default)
    {
        var entries = db.SleepEntries.AsNoTracking().Where(entry => entry.UserId == userId);
        var pagination = HistoryPage.From(page, await entries.CountAsync(cancellationToken));
        var rows = await WithScore(userId, entries.OrderByDescending(entry => entry.Date)
            .Skip(pagination.Offset).Take(HistoryPage.PageSize)).ToListAsync(cancellationToken);

        // La carte de score résume tout l'historique, quelle que soit la page affichée.
        var latest = pagination.Number == 1 ? rows.FirstOrDefault(row => row.TotalScore is not null) : null;
        if (latest is null && pagination.TotalCount > rows.Count)
        {
            var scoredEntries = entries.Where(entry =>
                db.SleepScores.Any(score => score.UserId == userId && score.Date == entry.Date));
            latest = await WithScore(userId, scoredEntries.OrderByDescending(entry => entry.Date))
                .FirstOrDefaultAsync(cancellationToken);
        }

        var zone = await EntryTime.ProfileZoneAsync(db, userId, cancellationToken);
        SleepEntryDto Convert(EntryWithScore row) => ToDto(row.Entry, row.TotalScore, zone);
        return new EntryHistory<SleepEntryDto>(pagination, rows.Select(Convert).ToList(), latest is null ? null : Convert(latest));
    }

    public async Task<SleepEntryDto?> GetEntryAsync(string userId, int id, CancellationToken cancellationToken = default)
    {
        var row = await WithScore(userId, db.SleepEntries.AsNoTracking()
                .Where(e => e.UserId == userId && e.Id == id))
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : ToDto(row.Entry, row.TotalScore, await EntryTime.ProfileZoneAsync(db, userId, cancellationToken));
    }

    public async Task<SaveResult<SleepEntrySaveResult>> SaveAsync(string userId, SaveSleepEntryCommand command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var date = command.Date;
        var bedtime = command.Bedtime;
        var wakeTime = command.WakeTime;
        var onset = command.SleepOnsetMinutes;
        var awakenings = command.Awakenings;

        SleepEntry? entry = null;
        if (command.Id is { } id)
        {
            entry = await db.SleepEntries.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId, cancellationToken);
            if (entry is null)
                return SleepEntrySaveResult.NotFound;
        }

        var today = await userClock.GetTodayAsync(userId, cancellationToken);
        // Une entrée déjà enregistrée reste modifiable le jour où le nouveau fuseau est encore à la veille.
        if (entry is not null && entry.Date > today) today = entry.Date;
        var errors = SleepEntryValidator.Validate(command, today);
        if (errors.Count > 0)
            return new(errors.Count == 1 && errors[0].Code == "invalid_duration"
                ? SleepEntrySaveResult.InvalidDuration : SleepEntrySaveResult.InvalidInput, errors);

        // Vérification préalable ; l'index unique (UserId, Date) couvre aussi deux envois simultanés
        if (await db.SleepEntries.AnyAsync(e => e.UserId == userId && e.Date == date && e.Id != (command.Id ?? 0), cancellationToken))
            return SleepEntrySaveResult.DuplicateDate;

        var previousDate = entry?.Date;
        if (entry is null)
        {
            var zone = await EntryTime.ProfileZoneAsync(db, userId, cancellationToken);
            entry = new SleepEntry { UserId = userId, CreatedAt = DateTime.UtcNow, RecordedTimeZoneId = zone.Id };
            db.SleepEntries.Add(entry);
        }

        entry.Date = date;
        entry.Bedtime = bedtime;
        entry.WakeTime = wakeTime;
        entry.SleepOnsetMinutes = onset;
        entry.Awakenings = awakenings;
        entry.QualityRating = command.QualityRating;
        entry.RefreshmentRating = command.RefreshmentRating;
        entry.Notes = string.IsNullOrWhiteSpace(command.Notes) ? null : command.Notes.Trim();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: var n } && UniqueViolationNumbers.Contains(n))
        {
            logger.LogInformation("Nuit en double refusée par l'index unique (UserId, Date).");
            db.ChangeTracker.Clear();
            return SleepEntrySaveResult.DuplicateDate;
        }

        // Score de la nuit (et régularité des nuits suivantes) ; l'ancienne date aussi si elle a changé
        await changes.HandleAsync(userId, previousDate is { } previous && previous != date ? [previous, date] : [date], cancellationToken);
        return SleepEntrySaveResult.Saved;
    }

    public async Task<ExpressEntryDto> GetExpressEntryAsync(string userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        // Aucune veille possible pour la plus petite date (AddDays(-1) lèverait une exception)
        var hasPreviousDate = date > DateOnly.MinValue;
        var previousDate = hasPreviousDate ? date.AddDays(-1) : date;
        var rows = await WithScore(userId, db.SleepEntries.AsNoTracking()
                .Where(e => e.UserId == userId && (e.Date == date || e.Date == previousDate)))
            .ToListAsync(cancellationToken);
        var previous = hasPreviousDate ? rows.FirstOrDefault(r => r.Entry.Date == previousDate) : null;
        return new ExpressEntryDto(
            date,
            previous is null ? null : ToDto(previous.Entry, previous.TotalScore, await EntryTime.ProfileZoneAsync(db, userId, cancellationToken)),
            rows.Any(r => r.Entry.Date == date));
    }

    public async Task<bool> DeleteAsync(string userId, int id, CancellationToken cancellationToken = default)
    {
        var entry = await db.SleepEntries.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId, cancellationToken);
        if (entry is null)
            return false;

        db.SleepEntries.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);

        // Supprime le score de la nuit et recalcule la régularité des nuits suivantes
        await changes.HandleAsync(userId, [entry.Date], cancellationToken);
        return true;
    }

    public async Task<SleepDurationDto> CalculateDurationAsync(
        string userId, TimeOnly bedtime, TimeOnly wakeTime, int sleepOnsetMinutes, int awakenings, CancellationToken cancellationToken = default)
    {
        var targetHours = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => (decimal?)u.TargetSleepHours)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Utilisateur introuvable : {userId}.");

        var actual = SleepDurationRules.ActualSleepMinutes(bedtime, wakeTime, sleepOnsetMinutes, awakenings);
        var target = (int)Math.Round(targetHours * 60);
        return new SleepDurationDto
        {
            TimeInBedMinutes = SleepDurationRules.TimeInBedMinutes(bedtime, wakeTime),
            SleepOnsetMinutes = sleepOnsetMinutes,
            Awakenings = awakenings,
            MinutesPerAwakening = SleepDurationRules.MinutesPerAwakening,
            ActualSleepMinutes = actual,
            TargetMinutes = target,
            GapMinutes = actual - target
        };
    }

    private sealed class EntryWithScore
    {
        public required SleepEntry Entry { get; init; }
        public int? TotalScore { get; init; }
    }

    // Ajoute le TotalScore de la même date (SleepScores, UserId + Date), ou null s'il n'est pas encore calculé
    private IQueryable<EntryWithScore> WithScore(string userId, IQueryable<SleepEntry> entries) =>
        entries.Select(e => new EntryWithScore
        {
            Entry = e,
            TotalScore = db.SleepScores
                .Where(s => s.UserId == userId && s.Date == e.Date)
                .Select(s => (int?)s.TotalScore)
                .FirstOrDefault()
        });

    private static SleepEntryDto ToDto(SleepEntry e, int? totalScore, TimeZoneInfo zone)
    {
        var display = EntryTime.DisplayNight(e.Date, e.Bedtime, e.WakeTime, e.RecordedTimeZoneId, zone);
        return new SleepEntryDto
        {
            Id = e.Id,
            Date = e.Date,
            RecordedTimeZoneId = EntryTime.Zone(e.RecordedTimeZoneId).Id,
            DisplayBedtime = display.Bedtime,
            DisplayWakeTime = display.WakeTime,
            Bedtime = e.Bedtime,
            WakeTime = e.WakeTime,
            SleepOnsetMinutes = e.SleepOnsetMinutes,
            Awakenings = e.Awakenings,
            QualityRating = e.QualityRating,
            RefreshmentRating = e.RefreshmentRating,
            Notes = e.Notes,
            ActualSleepMinutes = SleepDurationRules.ActualSleepMinutes(e.Bedtime, e.WakeTime, e.SleepOnsetMinutes, e.Awakenings),
            TotalScore = totalScore
        };
    }
}
