// Services/Sleep/SleepTrackingService.cs — suivi du sommeil avec EF Core (remplace FakeSleepTrackingService).
// Toutes les requêtes filtrent par userId : la nuit d'un autre utilisateur est « introuvable ».
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Models.ViewModels.Tracking;

namespace sleeptracker.Services;

public class SleepTrackingService(ApplicationDbContext db, ILogger<SleepTrackingService> logger) : ISleepTrackingService
{
    // Même règle que le barème du Score de Sommeil (#14) et que l'ancien faux service.
    private const int MinutesPerAwakening = 5;
    private const int MinutesPerDay = 24 * 60;

    // Violation d'un index unique SQL Server (UserId + Date)
    private static readonly int[] UniqueViolationNumbers = [2601, 2627];

    public async Task<IReadOnlyList<SleepEntryViewModel>> GetEntriesAsync(string userId)
    {
        var rows = await WithScore(userId, db.SleepEntries.AsNoTracking()
                .Where(e => e.UserId == userId)
                .OrderByDescending(e => e.Date))
            .ToListAsync();
        return rows.Select(r => ToViewModel(r.Entry, r.TotalScore)).ToList();
    }

    public async Task<SleepEntryViewModel?> GetEntryAsync(string userId, int id)
    {
        var row = await WithScore(userId, db.SleepEntries.AsNoTracking()
                .Where(e => e.UserId == userId && e.Id == id))
            .FirstOrDefaultAsync();
        return row is null ? null : ToViewModel(row.Entry, row.TotalScore);
    }

    public async Task<SleepEntrySaveResult> SaveAsync(string userId, SleepEntryInputModel input)
    {
        var date = input.Date!.Value;
        var bedtime = input.Bedtime!.Value;
        var wakeTime = input.WakeTime!.Value;
        var onset = input.SleepOnsetMinutes!.Value;
        var awakenings = input.Awakenings!.Value;

        if (ActualSleepMinutes(bedtime, wakeTime, onset, awakenings) <= 0)
            return SleepEntrySaveResult.InvalidDuration;

        SleepEntry? entry = null;
        if (input.Id is { } id)
        {
            entry = await db.SleepEntries.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);
            if (entry is null)
                return SleepEntrySaveResult.NotFound;
        }

        // Vérification préalable ; l'index unique (UserId, Date) couvre aussi deux envois simultanés
        if (await db.SleepEntries.AnyAsync(e => e.UserId == userId && e.Date == date && e.Id != (input.Id ?? 0)))
            return SleepEntrySaveResult.DuplicateDate;

        if (entry is null)
        {
            entry = new SleepEntry { UserId = userId, CreatedAt = DateTime.UtcNow };
            db.SleepEntries.Add(entry);
        }

        entry.Date = date;
        entry.Bedtime = bedtime;
        entry.WakeTime = wakeTime;
        entry.SleepOnsetMinutes = onset;
        entry.Awakenings = awakenings;
        entry.QualityRating = input.QualityRating!.Value;
        entry.RefreshmentRating = input.RefreshmentRating!.Value;
        entry.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: var n } && UniqueViolationNumbers.Contains(n))
        {
            logger.LogInformation("Nuit en double refusée par l'index unique (UserId, Date).");
            db.ChangeTracker.Clear();
            return SleepEntrySaveResult.DuplicateDate;
        }

        // TODO (#14) : ISleepScoreService.ComputeAndSaveAsync(userId, date) ; si la date d'une nuit modifiée
        // a changé, aussi pour l'ancienne date (son score doit disparaître et les nuits suivantes être recalculées).
        return SleepEntrySaveResult.Saved;
    }

    public async Task<bool> DeleteAsync(string userId, int id)
    {
        var entry = await db.SleepEntries.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);
        if (entry is null)
            return false;

        db.SleepEntries.Remove(entry);
        await db.SaveChangesAsync();

        // TODO (#14) : ISleepScoreService.ComputeAndSaveAsync(userId, entry.Date) supprime le score de la nuit
        // et recalcule la régularité des nuits suivantes.
        return true;
    }

    public async Task<SleepDurationViewModel> CalculateDurationAsync(
        string userId, TimeOnly bedtime, TimeOnly wakeTime, int sleepOnsetMinutes, int awakenings)
    {
        var targetHours = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => (decimal?)u.TargetSleepHours)
            .SingleOrDefaultAsync()
            ?? throw new InvalidOperationException($"Utilisateur introuvable : {userId}.");

        var actual = ActualSleepMinutes(bedtime, wakeTime, sleepOnsetMinutes, awakenings);
        var target = (int)Math.Round(targetHours * 60);
        return new SleepDurationViewModel
        {
            TimeInBedMinutes = TimeInBedMinutes(bedtime, wakeTime),
            SleepOnsetMinutes = sleepOnsetMinutes,
            Awakenings = awakenings,
            MinutesPerAwakening = MinutesPerAwakening,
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

    // Un lever plus tôt que le coucher (ou égal) veut dire « le lendemain ».
    private static int TimeInBedMinutes(TimeOnly bedtime, TimeOnly wakeTime)
    {
        var minutes = (int)(wakeTime - bedtime).TotalMinutes;
        return minutes <= 0 ? minutes + MinutesPerDay : minutes;
    }

    private static int ActualSleepMinutes(TimeOnly bedtime, TimeOnly wakeTime, int onset, int awakenings) =>
        TimeInBedMinutes(bedtime, wakeTime) - onset - awakenings * MinutesPerAwakening;

    private static SleepEntryViewModel ToViewModel(SleepEntry e, int? totalScore) => new()
    {
        Id = e.Id,
        Date = e.Date,
        Bedtime = e.Bedtime,
        WakeTime = e.WakeTime,
        SleepOnsetMinutes = e.SleepOnsetMinutes,
        Awakenings = e.Awakenings,
        QualityRating = e.QualityRating,
        RefreshmentRating = e.RefreshmentRating,
        Notes = e.Notes,
        ActualSleepMinutes = ActualSleepMinutes(e.Bedtime, e.WakeTime, e.SleepOnsetMinutes, e.Awakenings),
        TotalScore = totalScore
    };
}
