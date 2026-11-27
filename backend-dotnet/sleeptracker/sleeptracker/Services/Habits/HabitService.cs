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

    public async Task<IReadOnlyList<HabitEntryDto>> GetEntriesAsync(string userId, CancellationToken cancellationToken = default) =>
        await WithScore(userId, db.HabitEntries.AsNoTracking()
                .Where(h => h.UserId == userId)
                .OrderByDescending(h => h.Date))
            .ToListAsync(cancellationToken);

    public async Task<HabitEntryDto?> GetEntryAsync(string userId, int id, CancellationToken cancellationToken = default) =>
        await WithScore(userId, db.HabitEntries.AsNoTracking()
                .Where(h => h.UserId == userId && h.Id == id))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<SaveResult<HabitEntrySaveResult>> SaveAsync(string userId, SaveHabitEntryCommand command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var errors = HabitEntryValidator.Validate(command, await userClock.GetTodayAsync(userId, cancellationToken));
        if (errors.Count > 0)
            return new(HabitEntrySaveResult.InvalidInput, errors);

        var date = command.Date;

        HabitEntry? entry = null;
        if (command.Id is { } id)
        {
            entry = await db.HabitEntries.FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId, cancellationToken);
            if (entry is null)
                return HabitEntrySaveResult.NotFound;
        }

        // Vérification préalable ; l'index unique (UserId, Date) couvre aussi deux envois simultanés
        if (await db.HabitEntries.AnyAsync(h => h.UserId == userId && h.Date == date && h.Id != (command.Id ?? 0), cancellationToken))
            return HabitEntrySaveResult.DuplicateDate;

        var previousDate = entry?.Date;
        if (entry is null)
        {
            entry = new HabitEntry { UserId = userId };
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

    // Ajoute le HabitScore de la même date (SleepScores, UserId + Date), ou null s'il n'est pas encore calculé
    private IQueryable<HabitEntryDto> WithScore(string userId, IQueryable<HabitEntry> entries) =>
        entries.Select(h => new HabitEntryDto
        {
            Id = h.Id,
            Date = h.Date,
            CaffeineLastTime = h.CaffeineLastTime,
            AlcoholDrinks = h.AlcoholDrinks,
            ScreenMinutesBeforeBed = h.ScreenMinutesBeforeBed,
            ExerciseMinutes = h.ExerciseMinutes,
            StressLevel = h.StressLevel,
            NapMinutes = h.NapMinutes,
            Notes = h.Notes,
            HabitScore = db.SleepScores
                .Where(s => s.UserId == userId && s.Date == h.Date)
                .Select(s => (int?)s.HabitScore)
                .FirstOrDefault()
        });
}
