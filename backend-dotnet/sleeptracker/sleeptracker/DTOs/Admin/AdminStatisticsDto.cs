namespace sleeptracker.DTOs.Admin;

public enum StatisticsPeriod { Day, Week, Month, Year }
public sealed record AdminStatisticsPoint(DateOnly Start, long? Registrations, long? Reports, long? Credits, long? ActiveAccounts, long? ArticleViews, bool ActivityMeasured);
public sealed record AdminArticleViews(int ArticleId, string? Title, long Views);
public sealed record AdminStatisticsDto(DateOnly From, DateOnly To, StatisticsPeriod Period,
    DateTime? CollectionStartedAt, IReadOnlyList<AdminStatisticsPoint> Points,
    long? ActiveAccounts, IReadOnlyList<AdminArticleViews> Articles, sleeptracker.Services.AdminStatisticsAccess? Access = null);
public sealed record AdminStatisticsPanel(DateOnly? From, DateOnly? To, StatisticsPeriod? Period, AdminStatisticsDto? Results);
