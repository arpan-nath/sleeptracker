using sleeptracker.Enums;
namespace sleeptracker.DTOs.Admin;

public sealed record AdminUserDto(string Id, string Email, AccountStatus Status, IReadOnlyList<string> Roles);
public sealed record AdminUserPageDto(IReadOnlyList<AdminUserDto> Users, string Search, int Page, int PageCount, int Total, string? RoleFilter = null, AccountStatus? Status = null);
public sealed record AdminUserCreditTransactionDto(int Id, CreditTransactionType Type, int Amount, int Balance, string ReferenceId, DateTime CreatedAt);
public sealed record AdminUserReportDto(int Id, DateOnly DateRangeStart, DateOnly DateRangeEnd, DateTime CreatedAt);
public sealed record AdminUserDetailDto(
    AdminUserDto User,
    bool CanChangeStatus,
    IReadOnlyList<string> EditableRoles,
    string Version = "",
    int CreditBalance = 0,
    IReadOnlyList<AdminUserCreditTransactionDto>? RecentCreditTransactions = null,
    int ReportCount = 0,
    IReadOnlyList<AdminUserReportDto>? RecentReports = null,
    IReadOnlyList<AdminAuditEntryDto>? RecentAuditLogs = null);
public enum AdminUserChangeStatus { Changed, Unchanged, NotFound, Forbidden, InvalidInput, Conflict }
