using sleeptracker.Enums;
namespace sleeptracker.DTOs.Admin;

public sealed record AdminUserDto(string Id, string Email, AccountStatus Status, IReadOnlyList<string> Roles);
public sealed record AdminUserPageDto(IReadOnlyList<AdminUserDto> Users, string Search, int Page, int PageCount, int Total);
public sealed record AdminUserDetailDto(AdminUserDto User, bool CanChangeStatus, IReadOnlyList<string> EditableRoles, string Version = "");
public enum AdminUserChangeStatus { Changed, Unchanged, NotFound, Forbidden, InvalidInput, Conflict }
