// Services/Scoring/SleepScoreService.cs — lit les nuits et habitudes, appelle le calculateur pur, enregistre les SleepScore.
// Aucun calcul de score ici : tout passe par ISleepScoreCalculator.
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Scoring;
using sleeptracker.Models;

namespace sleeptracker.Services.Scoring;

// Appelé par SleepDataChangeHandler après chaque changement de nuit ou d'habitudes.
public sealed class SleepScoreService(
    ApplicationDbContext db,
    ISleepScoreCalculator calculator,
    IOptions<ScoringOptions> options) : ISleepScoreService
{
    public Task<SleepScoreDto?> ComputeAndSaveAsync(string userId, DateOnly date, CancellationToken cancellationToken = default) =>
        DiscardScoreChangesOnFailure(() => ComputeAndSaveCoreAsync(userId, date, cancellationToken));

    public Task<int> RecalculateAllAsync(string userId, CancellationToken cancellationToken = default) =>
        DiscardScoreChangesOnFailure(() => RecalculateAllCoreAsync(userId, cancellationToken));

    private async Task<SleepScoreDto?> ComputeAndSaveCoreAsync(string userId, DateOnly date, CancellationToken cancellationToken)
    {
        var targetSleepHours = await GetTargetSleepHoursAsync(userId, cancellationToken);

        // La régularité d'une nuit dépend des WindowDays − 1 nuits précédentes : changer « date » touche donc
        // les nuits de date à date + span, et leurs fenêtres remontent jusqu'à date − span.
        var span = options.Value.Routine.WindowDays - 1;
        var from = date.AddDays(-span);
        var to = date.AddDays(span);

        var entries = await db.SleepEntries.AsNoTracking()
            .Where(e => e.UserId == userId && e.Date >= from && e.Date <= to)
            .ToListAsync(cancellationToken);
        var habits = await db.HabitEntries.AsNoTracking()
            .Where(h => h.UserId == userId && h.Date >= date && h.Date <= to)
            .ToDictionaryAsync(h => h.Date, cancellationToken);
        var scores = await db.SleepScores
            .Where(s => s.UserId == userId && s.Date >= date && s.Date <= to)
            .ToDictionaryAsync(s => s.Date, cancellationToken);

        var saved = Apply(userId, date, entries, habits, scores, targetSleepHours);
        foreach (var laterNight in entries.Where(e => e.Date > date).Select(e => e.Date).Distinct().Order())
            Apply(userId, laterNight, entries, habits, scores, targetSleepHours);

        await db.SaveChangesAsync(cancellationToken);
        return saved is null ? null : ToDto(saved);
    }

    private async Task<int> RecalculateAllCoreAsync(string userId, CancellationToken cancellationToken)
    {
        var targetSleepHours = await GetTargetSleepHoursAsync(userId, cancellationToken);

        var entries = await db.SleepEntries.AsNoTracking()
            .Where(e => e.UserId == userId)
            .ToListAsync(cancellationToken);
        var habits = await db.HabitEntries.AsNoTracking()
            .Where(h => h.UserId == userId)
            .ToDictionaryAsync(h => h.Date, cancellationToken);
        var scores = await db.SleepScores
            .Where(s => s.UserId == userId)
            .ToDictionaryAsync(s => s.Date, cancellationToken);

        // Scores dont la nuit a disparu
        foreach (var orphan in scores.Keys.Except(entries.Select(e => e.Date)).ToList())
            Apply(userId, orphan, entries, habits, scores, targetSleepHours);

        var count = 0;
        foreach (var night in entries.Select(e => e.Date).Distinct().Order())
        {
            Apply(userId, night, entries, habits, scores, targetSleepHours);
            count++;
        }

        await db.SaveChangesAsync(cancellationToken);
        return count;
    }

    public async Task<IReadOnlyList<SleepScoreDto>> GetScoresAsync(
        string userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        await db.SleepScores.AsNoTracking()
            .Where(s => s.UserId == userId && s.Date >= from && s.Date <= to)
            .OrderBy(s => s.Date)
            .Select(s => new SleepScoreDto(s.Id, s.Date, s.DurationScore, s.QualityScore,
                s.RoutineScore, s.TotalScore, s.HabitScore, s.ComponentsJson))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Le DbContext est partagé par la requête (service de suivi, handler) : si un calcul ou l'enregistrement échoue,
    /// les scores ajoutés, modifiés ou supprimés et pas encore enregistrés sont annulés, pour qu'un SaveChanges
    /// ultérieur dans la même requête ne les enregistre pas à moitié.
    /// </summary>
    private async Task<T> DiscardScoreChangesOnFailure<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch
        {
            db.ChangeTracker.DetectChanges();
            foreach (var entry in db.ChangeTracker.Entries<SleepScore>().ToList())
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        entry.State = EntityState.Detached;
                        break;
                    case EntityState.Modified or EntityState.Deleted:
                        entry.CurrentValues.SetValues(entry.OriginalValues);
                        entry.State = EntityState.Unchanged;
                        break;
                }
            }
            throw;
        }
    }

    /// <summary>Calcule et ajoute ou met à jour le score d'une date ; le supprime si la nuit n'existe pas.</summary>
    private SleepScore? Apply(
        string userId,
        DateOnly date,
        IReadOnlyList<SleepEntry> entries,
        IReadOnlyDictionary<DateOnly, HabitEntry> habits,
        Dictionary<DateOnly, SleepScore> scores,
        decimal targetSleepHours)
    {
        var night = entries.FirstOrDefault(e => e.Date == date);
        scores.TryGetValue(date, out var score);

        if (night is null)
        {
            if (score is not null)
            {
                db.SleepScores.Remove(score);
                scores.Remove(date);
            }
            return null;
        }

        var result = calculator.Calculate(night, entries, targetSleepHours, habits.GetValueOrDefault(date));

        if (score is null)
        {
            score = new SleepScore { UserId = userId, Date = date };
            db.SleepScores.Add(score);
            scores[date] = score;
        }

        score.DurationScore = result.DurationScore;
        score.QualityScore = result.QualityScore;
        score.RoutineScore = result.RoutineScore;
        score.TotalScore = result.TotalScore;
        score.HabitScore = result.HabitScore;
        score.ComponentsJson = result.ToComponentsJson();
        return score;
    }

    private static SleepScoreDto ToDto(SleepScore score) => new(
        score.Id, score.Date, score.DurationScore, score.QualityScore, score.RoutineScore,
        score.TotalScore, score.HabitScore, score.ComponentsJson);

    private async Task<decimal> GetTargetSleepHoursAsync(string userId, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => (decimal?)u.TargetSleepHours)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new InvalidOperationException($"Utilisateur introuvable : {userId}.");
}
