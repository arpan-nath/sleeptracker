using System.ComponentModel.DataAnnotations;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Localization;

namespace sleeptracker.DTOs.Reports;

public sealed record ReportsPageApiDto(
    ReportsPageDto Page,
    DateOnly DateRangeStart,
    DateOnly DateRangeEnd,
    int? PendingRequestId,
    string? Status,
    string? WeeklySummaryStatus,
    bool WeeklySummaryAvailable,
    int MaxRangeDays);

public sealed record CreateReportRequestApiDto(DateOnly? DateRangeStart, DateOnly? DateRangeEnd);

public sealed record CreateReportApiDto(int Id);

public sealed record ReportStatusApiDto(bool Ready);

public sealed record ReportEmailApiDto(string Status);

public sealed record WeeklySummaryRequestApiDto
{
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public bool? Enabled { get; init; }
}

public sealed record WeeklySummaryApiDto(string Status, bool Subscribed);
