using sleeptracker.Enums;

namespace sleeptracker.DTOs.Admin;

public sealed record AdminAuditEntryDto(
    int Id,
    DateTime CreatedAt,
    AuditAction Action,
    AuditCategory Category,
    string? PerformedByUserId,
    string? PerformedByEmail,
    string? AffectedUserId,
    string? AffectedUserEmail,
    string? Details,
    string? IpAddress);

public sealed record AdminAuditQuery(
    AuditCategory? Category = null,
    AuditAction? Action = null,
    string? Search = null,
    int Page = 1, DateOnly? From = null, DateOnly? To = null, string? RoleFilter = null, string? Importance = null);

public sealed record AdminAuditPageDto(
    IReadOnlyList<AdminAuditEntryDto> Entries,
    bool CanViewAllCategories,
    AuditCategory? Category,
    AuditAction? Action,
    string Search,
    int Page,
    int PageCount,
    int Total, DateOnly? From = null, DateOnly? To = null, string? RoleFilter = null, string? Importance = null);
