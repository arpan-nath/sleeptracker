// Données de test communes : nuits, habitudes et calculateur avec le barème v0 par défaut.
using System.Globalization;
using Microsoft.Extensions.Options;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Tests.Scoring;

internal static class TestData
{
    public const string UserId = "user-1";

    /// <summary>Date de référence fixe (jamais DateTime.Now dans les tests).</summary>
    public static readonly DateOnly Day = new(2026, 1, 15);

    public static TimeOnly T(string hhmm) => TimeOnly.ParseExact(hhmm, "HH:mm", CultureInfo.InvariantCulture);

    public static SleepEntry Night(
        DateOnly date,
        string bedtime = "23:00",
        string wakeTime = "07:00",
        int sleepOnsetMinutes = 0,
        int awakenings = 0,
        int quality = 10,
        int refreshment = 10) => new()
    {
        UserId = UserId,
        Date = date,
        Bedtime = T(bedtime),
        WakeTime = T(wakeTime),
        SleepOnsetMinutes = sleepOnsetMinutes,
        Awakenings = awakenings,
        QualityRating = quality,
        RefreshmentRating = refreshment,
        CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    /// <summary>Habitudes sans aucune pénalité (score 100) ; chaque test change une seule valeur.</summary>
    public static HabitEntry Habit(
        DateOnly date,
        string? caffeine = null,
        int alcohol = 0,
        int screen = 0,
        int stress = 1,
        int nap = 0,
        int exercise = 30) => new()
    {
        UserId = UserId,
        Date = date,
        CaffeineLastTime = caffeine is null ? null : T(caffeine),
        AlcoholDrinks = alcohol,
        ScreenMinutesBeforeBed = screen,
        StressLevel = stress,
        NapMinutes = nap,
        ExerciseMinutes = exercise
    };

    public static SleepScoreCalculator Calculator(ScoringOptions? options = null) =>
        new(Options.Create(options ?? new ScoringOptions()));

    /// <summary>Calcule une nuit seule (régularité : données insuffisantes), objectif 8 h, sans habitudes.</summary>
    public static ScoreResult Score(SleepEntry night, decimal targetHours = 8, HabitEntry? habit = null,
        IEnumerable<SleepEntry>? history = null, ScoringOptions? options = null) =>
        Calculator(options).Calculate(night, history ?? [], targetHours, habit);
}
