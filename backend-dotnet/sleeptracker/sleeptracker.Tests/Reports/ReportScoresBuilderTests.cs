// Chiffres d'un rapport : calculés par l'app à partir des nuits et des SleepScore, toujours les mêmes pour les mêmes nuits.
using sleeptracker.Services.Reports;
using sleeptracker.Services.Scoring;
using static sleeptracker.Services.Reports.ReportScoresBuilder;

namespace sleeptracker.Tests.Reports;

public class ReportScoresBuilderTests
{
    private static readonly DateOnly Start = new(2026, 10, 10);
    private static string Components(decimal subjective, decimal efficiency, decimal refreshment) =>
        new ScoreResult(0, 0, 0, 0, 0, new ScoreDetails("v0", Start,
            new DurationDetails(0, 0, 0, 0, 0),
            new QualityDetails(subjective, 90, efficiency, refreshment, subjective + efficiency + refreshment),
            new RoutineDetails(Start, Start, 0, true, null, null, null, null, null, 0),
            new HabitDetails(false, null, null, null, null, null, null))).ToComponentsJson();

    private static NightInput Night(int day, TimeOnly bed, TimeOnly wake, int quality, ScoreInput? score) =>
        new(Start.AddDays(day), bed, wake, 10, 2, quality, score);

    [Fact]
    public void Moyennes_et_regularite_viennent_des_nuits_de_la_plage()
    {
        var nights = new[]
        {
            // 23:00 → 07:00 : 480 − 10 − 2 × 5 = 460 min ; minuit → 08:00 : 460 min ; 22:00 → 06:00 : 460 min
            Night(2, new(22, 0), new(6, 0), 6, new ScoreInput(70, 30, 20, 20, Components(9, 8, 3))),
            Night(0, new(23, 0), new(7, 0), 8, new ScoreInput(80, 35, 25, 20, Components(12, 9, 4))),
            Night(1, new(0, 0), new(8, 0), 7, null)
        };

        var scores = Build(Start, Start.AddDays(2), nights, 480, dayStartHour: 18);

        Assert.Equal(3, scores.Nights);
        Assert.Equal(2, scores.ScoredNights);
        Assert.Equal(75, scores.AverageScore);
        Assert.Equal(32.5m, scores.AverageDurationScore);
        Assert.Equal(22.5m, scores.AverageQualityScore);
        Assert.Equal(20m, scores.AverageRoutineScore);
        Assert.Equal(10.5m, scores.AverageSubjectivePoints);
        Assert.Equal(8.5m, scores.AverageEfficiencyPoints);
        Assert.Equal(3.5m, scores.AverageRefreshmentPoints);
        Assert.Equal(460, scores.AverageSleepMinutes);
        Assert.Equal(-20, scores.AverageGapMinutes);
        Assert.Equal(7m, scores.AverageQuality);
        // Coucher à 22:00, 23:00 et 0:00 : écart-type (population) de 49 min, mesuré depuis 18 h comme le score
        Assert.Equal(49, scores.BedtimeStdDevMinutes);
        Assert.Equal(49, scores.WakeTimeStdDevMinutes);
        Assert.Equal([Start, Start.AddDays(1), Start.AddDays(2)], scores.NightList.Select(n => n.Date));
        Assert.Null(scores.NightList[1].Score);
    }

    [Fact]
    public void Memes_nuits_memes_chiffres()
    {
        var nights = new[] { Night(0, new(23, 30), new(7, 15), 7, new ScoreInput(81, 36, 22, 23, "illisible")) };

        Assert.Equal(Build(Start, Start, nights, 480, 18) with { NightList = [] },
            Build(Start, Start, nights.Reverse().ToArray(), 480, 18) with { NightList = [] });
        Assert.Null(Build(Start, Start, nights, 480, 18).AverageSubjectivePoints);
    }

    [Fact]
    public void Sans_nuit_le_calcul_est_refuse() =>
        Assert.Throws<ArgumentException>(() => Build(Start, Start, [], 480, 18));
}
