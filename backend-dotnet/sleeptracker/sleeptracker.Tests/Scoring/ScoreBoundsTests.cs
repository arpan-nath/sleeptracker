// Bornes du score : les maximums du moteur sont ceux des contraintes CHECK de SleepScore, et aucune configuration
// valide du barème (seuils, pentes, pénalités) ne peut produire un score que la base refuserait.
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Scoring;

public partial class ScoreBoundsTests
{
    [GeneratedRegex(@"^(\w+) BETWEEN 0 AND (\d+)$")]
    private static partial Regex BetweenZeroAnd();

    private static readonly Lazy<Dictionary<string, int>> Maximums = new(ReadCheckMaximums);

    private static Dictionary<string, int> CheckMaximums() => Maximums.Value;

    /// <summary>Maximum de chaque colonne d'après les contraintes CHECK du modèle EF (CK_SleepScore_*).</summary>
    private static Dictionary<string, int> ReadCheckMaximums()
    {
        using var db = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite("DataSource=:memory:").Options);
        // Les contraintes CHECK ne sont gardées que dans le modèle de conception (celui des migrations)
        return db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(SleepScore))!.GetCheckConstraints()
            .Select(c => BetweenZeroAnd().Match(c.Sql))
            .Where(m => m.Success)
            .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));
    }

    [Fact]
    public void Maximums_du_moteur_egalent_les_contraintes_CHECK_de_SleepScore()
    {
        var check = CheckMaximums();

        Assert.Equal(check[nameof(SleepScore.DurationScore)], SleepScoreCalculator.MaxDurationPoints);
        Assert.Equal(check[nameof(SleepScore.QualityScore)], SleepScoreCalculator.MaxQualityPoints);
        Assert.Equal(check[nameof(SleepScore.RoutineScore)], SleepScoreCalculator.MaxRoutinePoints);
        Assert.Equal(check[nameof(SleepScore.TotalScore)], SleepScoreCalculator.MaxTotalScore);
        Assert.Equal(check[nameof(SleepScore.HabitScore)], SleepScoreCalculator.MaxHabitScore);
    }

    [Fact]
    public void Sous_maximums_du_cahier_des_charges_sont_coherents()
    {
        Assert.Equal(SleepScoreCalculator.MaxQualityPoints,
            SleepScoreCalculator.MaxSubjectivePoints + SleepScoreCalculator.MaxEfficiencyPoints + SleepScoreCalculator.MaxRefreshmentPoints);
        Assert.Equal(SleepScoreCalculator.MaxRoutinePoints,
            SleepScoreCalculator.MaxBedtimePoints + SleepScoreCalculator.MaxWakeTimePoints);
        Assert.Equal(SleepScoreCalculator.MaxTotalScore,
            SleepScoreCalculator.MaxDurationPoints + SleepScoreCalculator.MaxQualityPoints + SleepScoreCalculator.MaxRoutinePoints);
    }

    public static TheoryData<int> Seeds()
    {
        var data = new TheoryData<int>();
        for (var seed = 1; seed <= 200; seed++)
            data.Add(seed);
        return data;
    }

    /// <summary>
    /// 200 barèmes valides tirés au hasard (graine fixe : reproductible), chacun essayé sur des nuits et des habitudes
    /// extrêmes : chaque composante reste dans les bornes des contraintes CHECK.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void Aucun_bareme_valide_ne_sort_des_bornes_CHECK(int seed)
    {
        var random = new Random(seed);
        var options = RandomValidOptions(random);
        Assert.True(Validate(options).Succeeded, $"Barème tiré invalide (graine {seed}) : {Validate(options).FailureMessage}");

        AssertWithinCheckBounds(options, random);
    }

    [Fact]
    public void Bareme_valide_le_plus_genereux_reste_dans_les_bornes()
    {
        // Pentes au maximum autorisé, seuils les plus serrés, aucune pénalité : tout pousse vers le haut.
        var options = new ScoringOptions
        {
            MinutesPerAwakening = 0,
            Duration = { FullPointsMaxDeviationMinutes = 1439, ZeroPointsMinDeviationMinutes = 1440 },
            Quality =
            {
                SubjectivePointsPerRating = 100, RefreshmentPointsPerRating = 100,
                EfficiencyZeroPointsPercent = 0, EfficiencyFullPointsPercent = 1
            },
            Routine =
            {
                InsufficientDataPoints = SleepScoreCalculator.MaxRoutinePoints, MinimumNights = 1,
                FullPointsMaxStdDevMinutes = 1439, ZeroPointsMinStdDevMinutes = 1440
            },
            Habits =
            {
                CaffeinePenalty = 0, AlcoholPenaltyPerDrink = 0, AlcoholMaxPenalty = 0, ScreenModeratePenalty = 0,
                ScreenHighPenalty = 0, StressPenaltyPerLevel = 0, NapPenalty = 0, NoExercisePenalty = 0
            }
        };
        Assert.True(Validate(options).Succeeded);

        AssertWithinCheckBounds(options, new Random(42));
    }

    [Fact]
    public void Bareme_valide_le_plus_severe_reste_dans_les_bornes()
    {
        // Pénalités au maximum autorisé : le score d'habitudes est planché à 0, jamais négatif.
        var options = new ScoringOptions
        {
            MinutesPerAwakening = 120,
            Duration = { FullPointsMaxDeviationMinutes = 0, ZeroPointsMinDeviationMinutes = 1 },
            Quality = { SubjectivePointsPerRating = 0, RefreshmentPointsPerRating = 0, EfficiencyZeroPointsPercent = 99, EfficiencyFullPointsPercent = 100 },
            Routine = { InsufficientDataPoints = 0, FullPointsMaxStdDevMinutes = 0, ZeroPointsMinStdDevMinutes = 1 },
            Habits =
            {
                CaffeinePenalty = 1000, AlcoholPenaltyPerDrink = 1000, AlcoholMaxPenalty = 1000, ScreenModeratePenalty = 1000,
                ScreenHighPenalty = 1000, StressPenaltyPerLevel = 1000, NapPenalty = 1000, NoExercisePenalty = 1000
            }
        };
        Assert.True(Validate(options).Succeeded);

        AssertWithinCheckBounds(options, new Random(7));
    }

    private static void AssertWithinCheckBounds(ScoringOptions options, Random random)
    {
        var check = CheckMaximums();
        var calculator = new SleepScoreCalculator(Options.Create(options));

        foreach (var night in Nights(random))
        {
            var history = Enumerable.Range(1, random.Next(0, 20))
                .Select(i => RandomNight(random, night.Date.AddDays(-i)))
                .ToList();
            var target = 4m + random.Next(0, 17) * 0.5m;

            foreach (var habit in Habits(random, night.Date))
            {
                var result = calculator.Calculate(night, history, target, habit);

                Assert.InRange(result.DurationScore, 0, check[nameof(SleepScore.DurationScore)]);
                Assert.InRange(result.QualityScore, 0, check[nameof(SleepScore.QualityScore)]);
                Assert.InRange(result.RoutineScore, 0, check[nameof(SleepScore.RoutineScore)]);
                Assert.InRange(result.TotalScore, 0, check[nameof(SleepScore.TotalScore)]);
                Assert.InRange(result.HabitScore, 0, check[nameof(SleepScore.HabitScore)]);
                Assert.Equal(result.DurationScore + result.QualityScore + result.RoutineScore, result.TotalScore);
            }
        }
    }

    // ---- Données -----------------------------------------------------------------------------------------

    private static ValidateOptionsResult Validate(ScoringOptions options) =>
        new DataAnnotationValidateOptions<ScoringOptions>(Options.DefaultName).Validate(Options.DefaultName, options);

    /// <summary>Barème tiré dans les plages [Range] et respectant les règles entre valeurs (seuil bas &lt; seuil haut).</summary>
    private static ScoringOptions RandomValidOptions(Random r)
    {
        decimal Dec(int max) => r.Next(0, max * 10 + 1) / 10m;
        (int Low, int High) Pair(int min, int max)
        {
            var a = r.Next(min, max + 1);
            var b = r.Next(min, max + 1);
            if (a == b) { if (b < max) b++; else a--; }
            return (Math.Min(a, b), Math.Max(a, b));
        }

        var deviation = Pair(0, 1440);
        var efficiency = Pair(0, 100);
        var stdDev = Pair(0, 1440);
        var screen = Pair(0, 1440);
        var window = r.Next(1, 367);

        return new ScoringOptions
        {
            MinutesPerAwakening = r.Next(0, 121),
            Duration = { FullPointsMaxDeviationMinutes = deviation.Low, ZeroPointsMinDeviationMinutes = Math.Max(1, deviation.High) },
            Quality =
            {
                SubjectivePointsPerRating = Dec(100), RefreshmentPointsPerRating = Dec(100),
                EfficiencyZeroPointsPercent = efficiency.Low, EfficiencyFullPointsPercent = efficiency.High
            },
            Routine =
            {
                WindowDays = window, MinimumNights = r.Next(1, window + 1),
                InsufficientDataPoints = Dec(SleepScoreCalculator.MaxRoutinePoints), DayStartHour = r.Next(0, 24),
                FullPointsMaxStdDevMinutes = stdDev.Low, ZeroPointsMinStdDevMinutes = Math.Max(1, stdDev.High)
            },
            Habits =
            {
                CaffeineCutoff = new TimeOnly(r.Next(0, 24), r.Next(0, 60)),
                CaffeinePenalty = Dec(1000), AlcoholPenaltyPerDrink = Dec(1000), AlcoholMaxPenalty = Dec(1000),
                ScreenModerateMinMinutes = screen.Low, ScreenModerateMaxMinutes = screen.High,
                ScreenModeratePenalty = Dec(1000), ScreenHighPenalty = Dec(1000),
                StressBaselineLevel = r.Next(0, 11), StressPenaltyPerLevel = Dec(1000),
                NapMaxMinutes = r.Next(0, 1441), NapPenalty = Dec(1000), NoExercisePenalty = Dec(1000)
            }
        };
    }

    private static string Time(Random r) => $"{r.Next(0, 24):00}:{r.Next(0, 60):00}";

    private static SleepEntry RandomNight(Random r, DateOnly date) =>
        Night(date, Time(r), Time(r), r.Next(0, 181), r.Next(0, 21), r.Next(1, 11), r.Next(1, 11));

    /// <summary>Nuits extrêmes (parfaite, nulle, coucher = lever, 24 h au lit) et quelques nuits au hasard.</summary>
    private static IEnumerable<SleepEntry> Nights(Random r)
    {
        yield return Night(Day, "23:00", "07:00", 0, 0, 10, 10);
        yield return Night(Day, "23:00", "23:01", 180, 20, 1, 1);
        yield return Night(Day, "07:00", "07:00", 0, 0, 10, 10);
        yield return Night(Day, "00:00", "23:59", 0, 0, 1, 10);
        for (var i = 0; i < 4; i++)
            yield return RandomNight(r, Day);
    }

    /// <summary>Sans habitudes, habitudes idéales, pires habitudes, et une journée au hasard.</summary>
    private static IEnumerable<HabitEntry?> Habits(Random r, DateOnly date)
    {
        yield return null;
        yield return Habit(date);
        yield return Habit(date, caffeine: "23:59", alcohol: 20, screen: 600, stress: 10, nap: 300, exercise: 0);
        yield return Habit(date, caffeine: r.Next(2) == 0 ? null : Time(r), alcohol: r.Next(0, 21), screen: r.Next(0, 601),
            stress: r.Next(1, 11), nap: r.Next(0, 301), exercise: r.Next(0, 601));
    }
}
