// Services/Dashboard/DashboardService.cs — lit les nuits, scores, habitudes, crédits et objectifs de l'utilisateur
// (EF Core, filtré par userId) et calcule les moyennes et la régularité affichées par /Dashboard.
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Dashboard;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services;

public sealed class DashboardService(
    ApplicationDbContext db,
    IOptions<ScoringOptions> options,
    ILogger<DashboardService> logger) : IDashboardService
{
    private const int RecentNightCount = 5;
    private const int MinutesPerDay = 24 * 60;

    public async Task<DashboardDto> GetAsync(string userId, int period, DateOnly today, CancellationToken cancellationToken = default)
    {
        period = DashboardPeriods.Normalize(period);
        var routine = options.Value.Routine;
        var from = today.AddDays(-(period - 1));

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.TargetSleepHours, u.Goal, u.Timezone })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Utilisateur introuvable : {userId}.");
        var zone = EntryTime.Zone(user.Timezone);
        var targetHours = user.TargetSleepHours ?? throw new InvalidOperationException("Profil personnel incomplet.");
        var targetMinutes = (int)Math.Round(targetHours * 60);

        var nights = db.SleepEntries.AsNoTracking().Where(e => e.UserId == userId);
        var totalNights = await nights.CountAsync(cancellationToken);
        var lastNight = await nights.MaxAsync(e => (DateOnly?)e.Date, cancellationToken);

        var periodRows = await WithScore(userId, nights.Where(e => e.Date >= from && e.Date <= today).OrderBy(e => e.Date))
            .ToListAsync(cancellationToken);
        var recentRows = await WithScore(userId, nights.OrderByDescending(e => e.Date).Take(RecentNightCount))
            .ToListAsync(cancellationToken);

        var periodNights = periodRows.Select(r => ToNight(r, routine.DayStartHour, zone)).ToList();

        var latestScore = await db.SleepScores.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.Date)
            .FirstOrDefaultAsync(cancellationToken);

        // Score d'habitudes : seulement pour une journée d'habitudes qui a aussi une nuit (donc un SleepScore)
        var latestHabit = await db.HabitEntries.AsNoTracking()
            .Where(h => h.UserId == userId)
            .Join(db.SleepScores.Where(s => s.UserId == userId), h => h.Date, s => s.Date,
                (h, s) => new { h.Date, s.HabitScore })
            .OrderByDescending(x => x.Date)
            .FirstOrDefaultAsync(cancellationToken);

        // Série et défis (#53) : dates de toutes les nuits (la série peut dépasser la période) et heures des derniers jours
        var dates = await nights.Select(e => e.Date).ToListAsync(cancellationToken);
        var challengeFrom = today.AddDays(-(Math.Max(routine.WindowDays, RegularityChallenges.WindowDays) - 1));
        var challengeNights = await nights
            .Where(e => e.Date >= challengeFrom && e.Date <= today)
            .Select(e => new { e.Date, e.Bedtime, e.WakeTime, e.RecordedTimeZoneId })
            .ToListAsync(cancellationToken);
        var challengeTimes = challengeNights.Select(e =>
        {
            var display = EntryTime.DisplayNight(e.Date, e.Bedtime, e.WakeTime, e.RecordedTimeZoneId, zone);
            return new RegularityChallenges.NightTimes(e.Date, TimeOnly.FromDateTime(display.Bedtime.DateTime),
                TimeOnly.FromDateTime(display.WakeTime.DateTime));
        }).ToList();

        var creditBalance = await db.CreditTransactions.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => (int?)c.Balance)
            .FirstOrDefaultAsync(cancellationToken) ?? 0;

        return new DashboardDto
        {
            Period = period,
            Today = today,
            TotalNights = totalNights,
            LastNightDate = lastNight,
            LatestScore = latestScore is null ? null : ToLatestScore(latestScore.Date, latestScore.TotalScore,
                latestScore.DurationScore, latestScore.QualityScore, latestScore.RoutineScore, latestScore.ComponentsJson),
            LatestHabitScore = latestHabit is null ? null : new LatestHabitScoreDto(latestHabit.Date, latestHabit.HabitScore),
            Summary = Summarize(periodNights, targetMinutes),
            Nights = periodNights,
            RecentNights = recentRows.Select(r => ToNight(r, routine.DayStartHour, zone)).ToList(),
            TargetSleepHours = targetHours,
            TargetSleepMinutes = targetMinutes,
            Goal = string.IsNullOrWhiteSpace(user.Goal) ? null : user.Goal,
            CreditBalance = creditBalance,
            RoutineWindowDays = routine.WindowDays,
            DayStartHour = routine.DayStartHour,
            Streak = RegularityChallenges.Streak(dates, today),
            Challenges = RegularityChallenges.Challenges(challengeTimes, today, routine)
        };
    }

    private sealed record NightRow(
        int Id, DateOnly Date, TimeOnly Bedtime, TimeOnly WakeTime, int SleepOnsetMinutes, int Awakenings,
        int QualityRating, string RecordedTimeZoneId, int? TotalScore);

    // Ajoute le TotalScore de la même date (SleepScores, UserId + Date), ou null s'il n'est pas encore calculé
    private IQueryable<NightRow> WithScore(string userId, IQueryable<Models.SleepEntry> entries) =>
        entries.Select(e => new NightRow(
            e.Id, e.Date, e.Bedtime, e.WakeTime, e.SleepOnsetMinutes, e.Awakenings, e.QualityRating, e.RecordedTimeZoneId,
            db.SleepScores
                .Where(s => s.UserId == userId && s.Date == e.Date)
                .Select(s => (int?)s.TotalScore)
                .FirstOrDefault()));

    private static DashboardNightDto ToNight(NightRow row, int dayStartHour, TimeZoneInfo zone)
    {
        var display = EntryTime.DisplayNight(row.Date, row.Bedtime, row.WakeTime, row.RecordedTimeZoneId, zone);
        var bedtime = TimeOnly.FromDateTime(display.Bedtime.DateTime);
        var wakeTime = TimeOnly.FromDateTime(display.WakeTime.DateTime);
        return new DashboardNightDto(row.Id, row.Date, bedtime, wakeTime,
            SinceDayStart(bedtime, dayStartHour), SinceDayStart(wakeTime, dayStartHour),
            SleepDurationRules.ActualSleepMinutes(row.Bedtime, row.WakeTime, row.SleepOnsetMinutes, row.Awakenings),
            row.QualityRating, row.TotalScore)
        {
            DisplayBedtime = display.Bedtime,
            DisplayWakeTime = display.WakeTime
        };
    }

    /// <summary>Minutes depuis l'heure de début de la « journée » (18 h) : 23 h → 300, 1 h → 420, 7 h → 780.</summary>
    private static int SinceDayStart(TimeOnly time, int dayStartHour) =>
        ((int)time.ToTimeSpan().TotalMinutes - dayStartHour * 60 + MinutesPerDay) % MinutesPerDay;

    private static PeriodSummaryDto Summarize(IReadOnlyList<DashboardNightDto> nights, int targetMinutes)
    {
        if (nights.Count == 0)
            return new PeriodSummaryDto();

        var averageSleep = (int)Math.Round(nights.Average(n => n.ActualSleepMinutes), MidpointRounding.AwayFromZero);
        var scored = nights.Where(n => n.TotalScore is not null).Select(n => n.TotalScore!.Value).ToList();
        var beds = nights.Select(n => (double)n.BedtimeMinutes).ToList();
        var wakes = nights.Select(n => (double)n.WakeTimeMinutes).ToList();

        return new PeriodSummaryDto
        {
            Nights = nights.Count,
            AverageSleepMinutes = averageSleep,
            AverageGapMinutes = averageSleep - targetMinutes,
            AverageQuality = Math.Round((decimal)nights.Average(n => n.QualityRating), 1, MidpointRounding.AwayFromZero),
            AverageScore = scored.Count == 0 ? null : (int)Math.Round(scored.Average(), MidpointRounding.AwayFromZero),
            BedtimeMeanMinutes = Round(beds.Average()),
            WakeTimeMeanMinutes = Round(wakes.Average()),
            BedtimeStdDevMinutes = Round(PopulationStdDev(beds)),
            WakeTimeStdDevMinutes = Round(PopulationStdDev(wakes))
        };
    }

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static double PopulationStdDev(IReadOnlyList<double> values)
    {
        var mean = values.Average();
        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / values.Count);
    }

    private LatestScoreDto ToLatestScore(DateOnly date, int total, int duration, int quality, int routine, string componentsJson)
    {
        QualityDetails? parts = null;
        try
        {
            parts = JsonSerializer.Deserialize<ScoreDetails>(componentsJson, ScoreDetails.JsonOptions)?.Quality;
        }
        catch (JsonException ex)
        {
            // Détail illisible (ancien format) : on affiche le score sans la décomposition de la qualité
            logger.LogWarning(ex, "Détail du score illisible pour la nuit du {Date}.", date);
        }

        return new LatestScoreDto(date, total, duration, quality, routine,
            parts?.SubjectivePoints, parts?.EfficiencyPoints, parts?.RefreshmentPoints);
    }
}
