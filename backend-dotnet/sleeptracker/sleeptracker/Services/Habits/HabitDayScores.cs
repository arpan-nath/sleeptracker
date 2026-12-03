using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;

namespace sleeptracker.Services.Habits;

/// <summary>Scores enregistrés pour des journées d'habitudes saisies, associés par date de saisie.</summary>
internal sealed record HabitDayScore
{
    public DateOnly Date { get; init; }
    public int Score { get; init; }
}

internal static class HabitDayScores
{
    internal static IQueryable<HabitDayScore> ForUser(ApplicationDbContext db, string userId) =>
        from habit in db.HabitEntries.AsNoTracking()
        where habit.UserId == userId
        join score in db.SleepScores.AsNoTracking()
            on new { habit.UserId, habit.Date } equals new { score.UserId, score.Date }
        select new HabitDayScore { Date = habit.Date, Score = score.HabitScore };
}
