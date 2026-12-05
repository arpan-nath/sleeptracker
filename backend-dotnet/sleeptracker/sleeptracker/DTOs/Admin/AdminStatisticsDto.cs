namespace sleeptracker.DTOs.Admin;

public enum StatisticsPeriod { Day, Week, Month, Year }
public sealed record AdminStatisticsPoint(DateOnly Start, long? Registrations, long? Reports, long? Credits, long? ActiveAccounts, long? ArticleViews, bool ActivityMeasured);
public sealed record AdminArticleViews(int ArticleId, string? Title, long Views);
public sealed record AdminStatisticsDto(DateOnly From, DateOnly To, StatisticsPeriod Period,
    DateTime? CollectionStartedAt, IReadOnlyList<AdminStatisticsPoint> Points,
    long? ActiveAccounts, IReadOnlyList<AdminArticleViews> Articles, sleeptracker.Services.AdminStatisticsAccess? Access = null, AdminPeriodComparison? Comparison = null);
public sealed record AdminStatisticsPanel(DateOnly? From, DateOnly? To, StatisticsPeriod? Period, AdminStatisticsDto? Results);

/// <summary>Une ligne autorisée, avec écarts uniquement lorsque les deux périodes sont complètes.</summary>
public sealed record AdminMetricComparison(string Label, long? Current, long? Previous, bool CurrentComplete, bool PreviousComplete)
{
    public long? Difference => CurrentComplete && PreviousComplete && Current.HasValue && Previous.HasValue ? Current.Value - Previous.Value : null;
    public decimal? PercentChange => Difference is { } delta && Previous is > 0 ? decimal.Round(delta * 100m / Previous.Value, 1) : null;
}
public sealed record AdminPeriodComparison(DateOnly PreviousFrom, DateOnly PreviousTo, IReadOnlyList<AdminMetricComparison> Metrics);
