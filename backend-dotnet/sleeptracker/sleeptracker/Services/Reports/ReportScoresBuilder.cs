// Services/Reports/ReportScoresBuilder.cs — chiffres d'un rapport (Report.ScoresJson) à partir des nuits et des
// SleepScore déjà calculés. Pur et déterministe : mêmes nuits, mêmes chiffres. L'IA ne reçoit que ce résultat.
using System.Text.Json;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Reports;

public static class ReportScoresBuilder
{
    private const int MinutesPerDay = 24 * 60;

    public sealed record NightInput(
        DateOnly Date, TimeOnly Bedtime, TimeOnly WakeTime, int SleepOnsetMinutes, int Awakenings, int QualityRating,
        ScoreInput? Score)
    {
        public string RecordedTimeZoneId { get; init; } = "UTC";
    }

    public sealed record ScoreInput(int TotalScore, int DurationScore, int QualityScore, int RoutineScore, string ComponentsJson);

    /// <param name="nights">Nuits de la plage (au moins une), dans n'importe quel ordre.</param>
    /// <param name="dayStartHour">Début de la « journée » de la régularité (Scoring:Routine:DayStartHour).</param>
    public static ReportScoresDto Build(DateOnly start, DateOnly end, IReadOnlyCollection<NightInput> nights,
        int targetSleepMinutes, int dayStartHour)
    {
        if (nights.Count == 0)
            throw new ArgumentException("Un rapport porte sur au moins une nuit.", nameof(nights));

        var ordered = nights.OrderBy(n => n.Date).ToList();
        var sleep = ordered.Select(n => SleepDurationRules.ActualSleepMinutes(n.Bedtime, n.WakeTime, n.SleepOnsetMinutes, n.Awakenings)).ToList();
        var scores = ordered.Where(n => n.Score is not null).Select(n => n.Score!).ToList();
        var quality = scores.Select(s => QualityOf(s.ComponentsJson)).Where(q => q is not null).Select(q => q!).ToList();
        var averageSleep = Round(sleep.Average());

        return new ReportScoresDto
        {
            Start = start,
            End = end,
            Nights = ordered.Count,
            ScoredNights = scores.Count,
            AverageScore = scores.Count == 0 ? null : Round(scores.Average(s => s.TotalScore)),
            AverageDurationScore = Average(scores, s => s.DurationScore),
            AverageQualityScore = Average(scores, s => s.QualityScore),
            AverageRoutineScore = Average(scores, s => s.RoutineScore),
            AverageSubjectivePoints = Average(quality, q => q.SubjectivePoints),
            AverageEfficiencyPoints = Average(quality, q => q.EfficiencyPoints),
            AverageRefreshmentPoints = Average(quality, q => q.RefreshmentPoints),
            AverageSleepMinutes = averageSleep,
            TargetSleepMinutes = targetSleepMinutes,
            AverageGapMinutes = averageSleep - targetSleepMinutes,
            AverageQuality = decimal.Round((decimal)ordered.Average(n => n.QualityRating), 1, MidpointRounding.AwayFromZero),
            BedtimeStdDevMinutes = Round(PopulationStdDev(ordered.Select(n => SinceDayStart(n.Bedtime, dayStartHour)).ToList())),
            WakeTimeStdDevMinutes = Round(PopulationStdDev(ordered.Select(n => SinceDayStart(n.WakeTime, dayStartHour)).ToList())),
            NightList = ordered.Select((n, i) => new ReportNightDto(n.Date, n.Bedtime, n.WakeTime, sleep[i], n.QualityRating, n.Score?.TotalScore)).ToList()
        };
    }

    // Détail illisible (ancien format) : la nuit compte dans le score, pas dans la décomposition de la qualité
    private static QualityDetails? QualityOf(string componentsJson)
    {
        if (string.IsNullOrWhiteSpace(componentsJson)) return null;
        try
        {
            return JsonSerializer.Deserialize<ScoreDetails>(componentsJson, ScoreDetails.JsonOptions)?.Quality;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static decimal? Average<T>(IReadOnlyCollection<T> items, Func<T, decimal> value) =>
        items.Count == 0 ? null : decimal.Round(items.Average(value), 1, MidpointRounding.AwayFromZero);

    /// <summary>Minutes depuis le début de la « journée » (18 h) : 23 h et 1 h restent proches, comme dans le score.</summary>
    private static double SinceDayStart(TimeOnly time, int dayStartHour) =>
        ((int)time.ToTimeSpan().TotalMinutes - dayStartHour * 60 + MinutesPerDay) % MinutesPerDay;

    private static double PopulationStdDev(IReadOnlyList<double> values)
    {
        var mean = values.Average();
        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / values.Count);
    }

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
