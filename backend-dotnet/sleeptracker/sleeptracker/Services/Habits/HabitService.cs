// Services/Habits/HabitService.cs — habitudes de vie avec EF Core. Toutes les requêtes filtrent par userId :
// l'entrée d'un autre utilisateur est « introuvable ».
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Models.ViewModels.Habits;

namespace sleeptracker.Services;

public class HabitService(ApplicationDbContext db, ILogger<HabitService> logger) : IHabitService
{
    // Violation d'un index unique SQL Server (UserId + Date)
    private static readonly int[] UniqueViolationNumbers = [2601, 2627];

    public async Task<IReadOnlyList<HabitEntryViewModel>> GetEntriesAsync(string userId) =>
        await WithScore(userId, db.HabitEntries.AsNoTracking()
                .Where(h => h.UserId == userId)
                .OrderByDescending(h => h.Date))
            .ToListAsync();

    public async Task<HabitEntryViewModel?> GetEntryAsync(string userId, int id) =>
        await WithScore(userId, db.HabitEntries.AsNoTracking()
                .Where(h => h.UserId == userId && h.Id == id))
            .FirstOrDefaultAsync();

    public async Task<HabitEntrySaveResult> SaveAsync(string userId, HabitEntryInputModel input)
    {
        var date = input.Date!.Value;

        HabitEntry? entry = null;
        if (input.Id is { } id)
        {
            entry = await db.HabitEntries.FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);
            if (entry is null)
                return HabitEntrySaveResult.NotFound;
        }

        // Vérification préalable ; l'index unique (UserId, Date) couvre aussi deux envois simultanés
        if (await db.HabitEntries.AnyAsync(h => h.UserId == userId && h.Date == date && h.Id != (input.Id ?? 0)))
            return HabitEntrySaveResult.DuplicateDate;

        if (entry is null)
        {
            entry = new HabitEntry { UserId = userId };
            db.HabitEntries.Add(entry);
        }

        entry.Date = date;
        entry.CaffeineLastTime = input.CaffeineLastTime;
        entry.AlcoholDrinks = input.AlcoholDrinks!.Value;
        entry.ScreenMinutesBeforeBed = input.ScreenMinutesBeforeBed!.Value;
        entry.ExerciseMinutes = input.ExerciseMinutes!.Value;
        entry.StressLevel = input.StressLevel!.Value;
        entry.NapMinutes = input.NapMinutes!.Value;
        entry.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: var n } && UniqueViolationNumbers.Contains(n))
        {
            logger.LogInformation("Journée d'habitudes en double refusée par l'index unique (UserId, Date).");
            db.ChangeTracker.Clear();
            return HabitEntrySaveResult.DuplicateDate;
        }

        // TODO (#14) : ISleepScoreService.ComputeAndSaveAsync(userId, date) pour recalculer le score d'habitudes ;
        // si la date d'une entrée modifiée a changé, aussi pour l'ancienne date.
        return HabitEntrySaveResult.Saved;
    }

    public async Task<bool> DeleteAsync(string userId, int id)
    {
        var entry = await db.HabitEntries.FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);
        if (entry is null)
            return false;

        db.HabitEntries.Remove(entry);
        await db.SaveChangesAsync();

        // TODO (#14) : ISleepScoreService.ComputeAndSaveAsync(userId, entry.Date) (le score d'habitudes du jour disparaît).
        return true;
    }

    // Ajoute le HabitScore de la même date (SleepScores, UserId + Date), ou null s'il n'est pas encore calculé
    private IQueryable<HabitEntryViewModel> WithScore(string userId, IQueryable<HabitEntry> entries) =>
        entries.Select(h => new HabitEntryViewModel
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
