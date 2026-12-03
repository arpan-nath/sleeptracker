using sleeptracker.DTOs.Common;
// Services/Habits/HabitService.cs — habitudes de vie avec EF Core. Toutes les requêtes filtrent par userId :
// l'entrée d'un autre utilisateur est « introuvable ».
using sleeptracker.Services.Validation;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Habits;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services;

public class HabitService(
    ApplicationDbContext db,
    IUserClock userClock,
    ISleepDataChangeHandler changes,
    ILogger<HabitService> logger) : IHabitService
{
    // Violation d'un index unique SQL Server (UserId + Date)
    private static readonly int[] UniqueViolationNumbers = [2601, 2627];

    public async Task<IReadOnlyList<HabitEntryDto>> GetEntriesAsync(string userId, CancellationToken cancellationToken = default)
    {
        var rows = await WithScore(userId, db.HabitEntries.AsNoTracking()
                .Where(h => h.UserId == userId)
                .OrderByDescending(h => h.Date))
            .ToListAsync(cancellationToken);
        var zone = await EntryTime.ProfileZoneAsync(db, userId, cancellationToken);
        return rows.Select(row => ToDto(row, zone)).ToList();
    }

    public async Task<EntryHistory<HabitEntryDto>> GetHistoryAsync(string userId, int page, CancellationToken cancellationToken = default)
    {
        var entries = db.HabitEntries.AsNoTracking().Where(entry => entry.UserId == userId);
        var pagination = HistoryPage.From(page, await entries.CountAsync(cancellationToken));
        var rows = await WithScore(userId, entries.OrderByDescending(entry => entry.Date)
            .Skip(pagination.Offset).Take(HistoryPage.PageSize)).ToListAsync(cancellationToken);

        // La carte de score résume tout l'historique, quelle que soit la page affichée.
        var latest = pagination.Number == 1 ? rows.FirstOrDefault(row => row.HabitScore is not null) : null;
        if (latest is null && pagination.TotalCount > rows.Count)
        {
            var scoredEntries = entries.Where(entry =>
                db.SleepScores.Any(score => score.UserId == userId && score.Date == entry.Date));
            latest = await WithScore(userId, scoredEntries.OrderByDescending(entry => entry.Date))
                .FirstOrDefaultAsync(cancellationToken);
        }

        var zone = await EntryTime.ProfileZoneAsync(db, userId, cancellationToken);
        HabitEntryDto Convert(EntryWithScore row) => ToDto(row, zone);
        return new EntryHistory<HabitEntryDto>(pagination, rows.Select(Convert).ToList(), latest is null ? null : Convert(latest));
    }

    public async Task<HabitEntryDto?> GetEntryAsync(string userId, int id, CancellationToken cancellationToken = default)
    {
        var row = await WithScore(userId, db.HabitEntries.AsNoTracking()
                .Where(h => h.UserId == userId && h.Id == id))
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : ToDto(row, await EntryTime.ProfileZoneAsync(db, userId, cancellationToken));
    }

    public async Task<SaveResult<HabitEntrySaveResult>> SaveAsync(string userId, SaveHabitEntryCommand command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var date = command.Date;

        HabitEntry? entry = null;
        if (command.Id is { } id)
        {
            entry = await db.HabitEntries.FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId, cancellationToken);
            if (entry is null)
                return HabitEntrySaveResult.NotFound;
        }

        var today = await userClock.GetTodayAsync(userId, cancellationToken);
        // Une entrée déjà enregistrée reste modifiable le jour où le nouveau fuseau est encore à la veille.
        if (entry is not null && entry.Date > today) today = entry.Date;
        var errors = HabitEntryValidator.Validate(command, today);
        if (errors.Count > 0)
            return new(HabitEntrySaveResult.InvalidInput, errors);

        // Vérification préalable ; l'index unique (UserId, Date) couvre aussi deux envois simultanés
        if (await db.HabitEntries.AnyAsync(h => h.UserId == userId && h.Date == date && h.Id != (command.Id ?? 0), cancellationToken))
            return HabitEntrySaveResult.DuplicateDate;

        var previousDate = entry?.Date;
        if (entry is null)
        {
            var zone = await EntryTime.ProfileZoneAsync(db, userId, cancellationToken);
            entry = new HabitEntry { UserId = userId, RecordedTimeZoneId = zone.Id };
            db.HabitEntries.Add(entry);
        }

        entry.Date = date;
        entry.CaffeineLastTime = command.CaffeineLastTime;
        entry.AlcoholDrinks = command.AlcoholDrinks;
        entry.ScreenMinutesBeforeBed = command.ScreenMinutesBeforeBed;
        entry.ExerciseMinutes = command.ExerciseMinutes;
        entry.StressLevel = command.StressLevel;
        entry.NapMinutes = command.NapMinutes;
        entry.Notes = string.IsNullOrWhiteSpace(command.Notes) ? null : command.Notes.Trim();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: var n } && UniqueViolationNumbers.Contains(n))
        {
            logger.LogInformation("Journée d'habitudes en double refusée par l'index unique (UserId, Date).");
            db.ChangeTracker.Clear();
            return HabitEntrySaveResult.DuplicateDate;
        }

        // Score d'habitudes du jour (porté par le SleepScore de la nuit) ; l'ancienne date aussi si elle a changé
        await changes.HandleAsync(userId, previousDate is { } previous && previous != date ? [previous, date] : [date], cancellationToken);
        return HabitEntrySaveResult.Saved;
    }

    public async Task<bool> DeleteAsync(string userId, int id, CancellationToken cancellationToken = default)
    {
        var entry = await db.HabitEntries.FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId, cancellationToken);
        if (entry is null)
            return false;

        db.HabitEntries.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);

        // Le score d'habitudes du jour disparaît (la nuit garde son Score de Sommeil)
        await changes.HandleAsync(userId, [entry.Date], cancellationToken);
        return true;
    }

    private sealed record EntryWithScore(HabitEntry Entry, int? HabitScore);

    // Ajoute le HabitScore de la même date (SleepScores, UserId + Date), ou null s'il n'est pas encore calculé
    private IQueryable<EntryWithScore> WithScore(string userId, IQueryable<HabitEntry> entries) =>
        entries.Select(h => new EntryWithScore(h, db.SleepScores
            .Where(s => s.UserId == userId && s.Date == h.Date)
            .Select(s => (int?)s.HabitScore)
            .FirstOrDefault()));

    private static HabitEntryDto ToDto(EntryWithScore row, TimeZoneInfo zone)
    {
        var entry = row.Entry;
        var origin = EntryTime.Zone(entry.RecordedTimeZoneId);
        return new HabitEntryDto
        {
            Id = entry.Id,
            Date = entry.Date,
            RecordedTimeZoneId = origin.Id,
            CaffeineLastTime = entry.CaffeineLastTime,
            DisplayCaffeineLastTime = entry.CaffeineLastTime is { } caffeine
                ? EntryTime.Display(entry.Date, caffeine, origin, zone) : null,
            AlcoholDrinks = entry.AlcoholDrinks,
            ScreenMinutesBeforeBed = entry.ScreenMinutesBeforeBed,
            ExerciseMinutes = entry.ExerciseMinutes,
            StressLevel = entry.StressLevel,
            NapMinutes = entry.NapMinutes,
            Notes = entry.Notes,
            HabitScore = row.HabitScore
        };
    }
}
