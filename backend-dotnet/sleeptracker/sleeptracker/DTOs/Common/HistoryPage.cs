namespace sleeptracker.DTOs.Common;

public sealed record HistoryPage(int Number, int PageCount, int TotalCount)
{
    public const int PageSize = 7;

    public int Offset => (Number - 1) * PageSize;

    public static HistoryPage From(int requestedPage, int totalCount)
    {
        var pageCount = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        return new HistoryPage(Math.Clamp(requestedPage, 1, pageCount), pageCount, totalCount);
    }
}

public sealed record EntryHistory<T>(HistoryPage Page, IReadOnlyList<T> Items, T? LatestScored) where T : class;
