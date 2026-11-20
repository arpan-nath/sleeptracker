// Services/Scoring/SleepScoreCalculator.cs — moteur de score déterministe (cahier des charges, section 6).
// Seuils, pentes et pénalités : ScoringOptions (section "Scoring" de appsettings.json).
// Maximums de points : constantes ci-dessous, fixées par le cahier des charges (section 6) et par les contraintes
// CHECK de SleepScore (CK_SleepScore_*) ; une configuration ne peut donc pas produire un score refusé par la base.
// Calculs en decimal (pas d'erreur d'arrondi binaire sur les .5) ; seule la racine carrée de l'écart-type passe par double.
using Microsoft.Extensions.Options;
using sleeptracker.Models;

namespace sleeptracker.Services.Scoring;

public sealed class SleepScoreCalculator(IOptions<ScoringOptions> options) : ISleepScoreCalculator
{
    // ---- Maximums (cahier des charges, section 6 ; CK_SleepScore_* en base) ------------------------------
    public const int MaxDurationPoints = 40;          // CK_SleepScore_DurationScore : 0-40
    public const int MaxQualityPoints = 30;           // CK_SleepScore_QualityScore : 0-30
    public const int MaxSubjectivePoints = 15;        //   dont qualité subjective
    public const int MaxEfficiencyPoints = 10;        //   dont efficacité
    public const int MaxRefreshmentPoints = 5;        //   dont sensation de repos
    public const int MaxRoutinePoints = 30;           // CK_SleepScore_RoutineScore : 0-30
    public const int MaxBedtimePoints = 15;           //   dont régularité du coucher
    public const int MaxWakeTimePoints = 15;          //   dont régularité du lever
    public const int MaxTotalScore = 100;             // CK_SleepScore_TotalScore : 0-100
    public const int MaxHabitScore = 100;             // CK_SleepScore_HabitScore : 0-100

    /// <summary>Note du détail quand la fenêtre de régularité contient trop peu de nuits.</summary>
    public const string InsufficientDataNote = "données insuffisantes";

    // Présentation du détail seulement (ComponentsJson), sans effet sur le score.
    private const int DetailDecimals = 2;

    private static readonly decimal MinutesPerDay = (decimal)TimeSpan.FromDays(1).TotalMinutes;
    private const decimal Percent = 100m;

    private readonly ScoringOptions _options = options.Value;

    public ScoreResult Calculate(SleepEntry night, IEnumerable<SleepEntry> routineEntries, decimal targetSleepHours, HabitEntry? habit)
    {
        ArgumentNullException.ThrowIfNull(night);
        ArgumentNullException.ThrowIfNull(routineEntries);

        // ---- Durée -------------------------------------------------------------------------------------
        // Temps au lit = lever − coucher, + 24 h si le lever n'est pas après le coucher (nuit qui traverse minuit,
        // ou lever = coucher : 24 h au lit).
        var timeInBed = Minutes(night.WakeTime) - Minutes(night.Bedtime);
        if (timeInBed <= 0)
            timeInBed += MinutesPerDay;

        // Durée réelle = temps au lit − endormissement − réveils × N min, planchée à 0.
        var actualSleep = Math.Max(0m,
            timeInBed - night.SleepOnsetMinutes - night.Awakenings * (decimal)_options.MinutesPerAwakening);

        var duration = _options.Duration;
        var targetMinutes = targetSleepHours * (decimal)TimeSpan.FromHours(1).TotalMinutes;
        var deviation = Math.Abs(actualSleep - targetMinutes);
        var durationPoints = Decreasing(deviation, duration.FullPointsMaxDeviationMinutes,
            duration.ZeroPointsMinDeviationMinutes, MaxDurationPoints);

        // ---- Qualité = subjective + efficacité + repos -------------------------------------------------
        var quality = _options.Quality;
        var subjectivePoints = Capped(night.QualityRating * quality.SubjectivePointsPerRating, MaxSubjectivePoints);
        var efficiencyPercent = actualSleep / timeInBed * Percent;
        var efficiencyPoints = Increasing(efficiencyPercent, quality.EfficiencyZeroPointsPercent,
            quality.EfficiencyFullPointsPercent, MaxEfficiencyPoints);
        var refreshmentPoints = Capped(night.RefreshmentRating * quality.RefreshmentPointsPerRating, MaxRefreshmentPoints);
        var qualityPoints = subjectivePoints + efficiencyPoints + refreshmentPoints;

        // ---- Régularité --------------------------------------------------------------------------------
        var routineDetails = CalculateRoutine(night, routineEntries);

        // ---- Arrondi : chaque composante une seule fois, puis bornée à son maximum -----------------------
        var durationScore = RoundAndClamp(durationPoints, MaxDurationPoints);
        var qualityScore = RoundAndClamp(qualityPoints, MaxQualityPoints);
        var routineScore = RoundAndClamp(routineDetails.Points, MaxRoutinePoints);

        var (habitScore, habitDetails) = CalculateHabits(habit);

        var details = new ScoreDetails(
            _options.Version,
            night.Date,
            new DurationDetails(Detail(timeInBed), Detail(actualSleep), Detail(targetMinutes), Detail(deviation), Detail(durationPoints)),
            new QualityDetails(Detail(subjectivePoints), Detail(efficiencyPercent), Detail(efficiencyPoints),
                Detail(refreshmentPoints), Detail(qualityPoints)),
            routineDetails with
            {
                BedtimeStdDevMinutes = Detail(routineDetails.BedtimeStdDevMinutes),
                WakeTimeStdDevMinutes = Detail(routineDetails.WakeTimeStdDevMinutes),
                BedtimePoints = Detail(routineDetails.BedtimePoints),
                WakeTimePoints = Detail(routineDetails.WakeTimePoints),
                Points = Detail(routineDetails.Points)
            },
            habitDetails);

        return new ScoreResult(durationScore, qualityScore, routineScore,
            durationScore + qualityScore + routineScore, habitScore, details);
    }

    private RoutineDetails CalculateRoutine(SleepEntry night, IEnumerable<SleepEntry> routineEntries)
    {
        var routine = _options.Routine;
        var windowEnd = night.Date;
        var windowStart = windowEnd.AddDays(-(routine.WindowDays - 1));

        // Une nuit par date ; la nuit notée remplace une éventuelle autre entrée à la même date.
        var nights = routineEntries
            .Where(e => e.Date >= windowStart && e.Date <= windowEnd && e.Date != night.Date)
            .GroupBy(e => e.Date)
            .Select(g => g.First())
            .Append(night)
            .OrderBy(e => e.Date)
            .ToList();

        if (nights.Count < routine.MinimumNights)
        {
            return new RoutineDetails(windowStart, windowEnd, nights.Count, InsufficientData: true, InsufficientDataNote,
                null, null, null, null, routine.InsufficientDataPoints);
        }

        // Minutes depuis DayStartHour : 23 h et 1 h restent proches (300 et 420 min depuis 18 h), au lieu de 1380 et 60.
        var dayStart = (decimal)TimeSpan.FromHours(routine.DayStartHour).TotalMinutes;
        decimal SinceDayStart(TimeOnly time) => (Minutes(time) - dayStart + MinutesPerDay) % MinutesPerDay;

        var bedtimeStdDev = PopulationStdDev(nights.Select(n => SinceDayStart(n.Bedtime)).ToList());
        var wakeTimeStdDev = PopulationStdDev(nights.Select(n => SinceDayStart(n.WakeTime)).ToList());

        var bedtimePoints = Decreasing(bedtimeStdDev, routine.FullPointsMaxStdDevMinutes,
            routine.ZeroPointsMinStdDevMinutes, MaxBedtimePoints);
        var wakeTimePoints = Decreasing(wakeTimeStdDev, routine.FullPointsMaxStdDevMinutes,
            routine.ZeroPointsMinStdDevMinutes, MaxWakeTimePoints);

        return new RoutineDetails(windowStart, windowEnd, nights.Count, InsufficientData: false, null,
            bedtimeStdDev, wakeTimeStdDev, bedtimePoints, wakeTimePoints, bedtimePoints + wakeTimePoints);
    }

    private (int Score, HabitDetails Details) CalculateHabits(HabitEntry? habit)
    {
        if (habit is null)
            return (0, new HabitDetails(HabitScoreAvailable: false, null, null, null, null, null, null));

        var h = _options.Habits;

        // null = pas de caféine ; pénalité seulement strictement après l'heure limite.
        var caffeine = habit.CaffeineLastTime is { } lastCaffeine && lastCaffeine > h.CaffeineCutoff ? h.CaffeinePenalty : 0m;
        var alcohol = Math.Min(Math.Max(0, habit.AlcoholDrinks) * h.AlcoholPenaltyPerDrink, h.AlcoholMaxPenalty);
        var screen = habit.ScreenMinutesBeforeBed > h.ScreenModerateMaxMinutes ? h.ScreenHighPenalty
            : habit.ScreenMinutesBeforeBed >= h.ScreenModerateMinMinutes ? h.ScreenModeratePenalty
            : 0m;
        var stress = Math.Max(0, habit.StressLevel - h.StressBaselineLevel) * h.StressPenaltyPerLevel;
        var nap = habit.NapMinutes > h.NapMaxMinutes ? h.NapPenalty : 0m;
        var exercise = habit.ExerciseMinutes <= 0 ? h.NoExercisePenalty : 0m;

        var score = Math.Max(0m, MaxHabitScore - (caffeine + alcohol + screen + stress + nap + exercise));
        return (RoundAndClamp(score, MaxHabitScore),
            new HabitDetails(HabitScoreAvailable: true, caffeine, alcohol, screen, stress, nap, exercise));
    }

    // ---- Outils -----------------------------------------------------------------------------------------

    /// <summary>Minutes depuis minuit, exactes (calculées sur les ticks).</summary>
    private static decimal Minutes(TimeOnly time) => (decimal)time.Ticks / TimeSpan.TicksPerMinute;

    /// <summary>Tous les points jusqu'à <paramref name="fullAt"/>, aucun à partir de <paramref name="zeroAt"/>, linéaire entre les deux.</summary>
    private static decimal Decreasing(decimal value, decimal fullAt, decimal zeroAt, decimal maxPoints)
    {
        if (value <= fullAt) return maxPoints;
        if (value >= zeroAt) return 0m;
        return maxPoints * (zeroAt - value) / (zeroAt - fullAt);
    }

    /// <summary>Aucun point jusqu'à <paramref name="zeroAt"/>, tous à partir de <paramref name="fullAt"/>, linéaire entre les deux.</summary>
    private static decimal Increasing(decimal value, decimal zeroAt, decimal fullAt, decimal maxPoints)
    {
        if (value >= fullAt) return maxPoints;
        if (value <= zeroAt) return 0m;
        return maxPoints * (value - zeroAt) / (fullAt - zeroAt);
    }

    private static decimal Capped(decimal points, decimal max) => Math.Clamp(points, 0m, max);

    private static int RoundAndClamp(decimal points, int max) =>
        (int)Math.Clamp(Math.Round(points, MidpointRounding.AwayFromZero), 0m, max);

    private static decimal PopulationStdDev(IReadOnlyList<decimal> values)
    {
        var mean = values.Sum() / values.Count;
        var variance = values.Sum(v => (v - mean) * (v - mean)) / values.Count;
        return (decimal)Math.Sqrt((double)variance);
    }

    private static decimal Detail(decimal value) => Math.Round(value, DetailDecimals, MidpointRounding.AwayFromZero);

    private static decimal? Detail(decimal? value) => value is null ? null : Detail(value.Value);
}
