namespace sleeptracker.DTOs.Admin;

public enum StatisticsComparisonMode { None, Previous, Custom }
public enum StatisticsPeriod { Day, Week, Month, Year }
public sealed record AdminStatisticsPoint(DateOnly Start, long? Registrations, long? Reports, long? Credits, long? ActiveAccounts, long? ArticleViews, bool ActivityMeasured);
public sealed record AdminArticleViews(int ArticleId, string? Title, long Views);
public sealed record AdminStatisticsDto(DateOnly From, DateOnly To, StatisticsPeriod Period,
    DateTime? CollectionStartedAt, IReadOnlyList<AdminStatisticsPoint> Points,
    long? ActiveAccounts, IReadOnlyList<AdminArticleViews> Articles, sleeptracker.Services.AdminStatisticsAccess? Access = null, AdminPeriodComparison? Comparison = null, StatisticsComparisonMode ComparisonMode = StatisticsComparisonMode.Previous, IReadOnlyList<AdminMetricComparison>? ObservedMetrics = null);
public sealed record AdminStatisticsPanel(DateOnly? From, DateOnly? To, StatisticsPeriod? Period, AdminStatisticsDto? Results, StatisticsComparisonMode ComparisonMode = StatisticsComparisonMode.Previous, DateOnly? ReferenceFrom = null, DateOnly? ReferenceTo = null);

/// <summary>Une ligne autorisée, avec écarts uniquement lorsque les deux périodes sont complètes.</summary>
public sealed record AdminMetricComparison(string Label, long? Current, long? Previous, bool CurrentComplete, bool PreviousComplete, int CurrentDays = 1, int PreviousDays = 1, bool DailyAverageSupported = true)
{
    public long? Difference => CurrentDays == PreviousDays && CurrentComplete && PreviousComplete && Current.HasValue && Previous.HasValue ? Current.Value - Previous.Value : null;
    public decimal? CurrentDailyAverage => DailyAverageSupported && CurrentComplete && CurrentDays > 0 && Current.HasValue ? decimal.Round(Current.Value / (decimal)CurrentDays, 2) : null;
    public decimal? PreviousDailyAverage => DailyAverageSupported && PreviousComplete && PreviousDays > 0 && Previous.HasValue ? decimal.Round(Previous.Value / (decimal)PreviousDays, 2) : null;
    public decimal? DailyAverageDifference => CurrentDailyAverage.HasValue && PreviousDailyAverage.HasValue
        ? decimal.Round(Current!.Value / (decimal)CurrentDays - Previous!.Value / (decimal)PreviousDays, 2) : null;
    public decimal? PercentChange => Difference is { } delta && Previous is > 0 ? decimal.Round(delta * 100m / Previous.Value, 1) : null;
}
public sealed record AdminPeriodComparison(DateOnly PreviousFrom, DateOnly PreviousTo, IReadOnlyList<AdminMetricComparison> Metrics);
