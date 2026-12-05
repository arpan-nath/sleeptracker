namespace sleeptracker.DTOs.Common;

public sealed record AdminCatalogPage<T>(IReadOnlyList<T> Items, int Page, int PageCount, int Total);
