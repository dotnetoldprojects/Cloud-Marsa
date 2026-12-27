namespace Marina.Modules.Identity.Contracts;

public sealed record CreateUserRequest(
    string UserName,
    string Password,
    string FullNameAr,
    string? Mobile,
    string? Email,
    int? JobId,
    IReadOnlyList<int>? RoleIds,
    IReadOnlyList<int>? DepartmentIds);

public sealed record UpdateUserRequest(
    string FullNameAr,
    string? Mobile,
    string? Email,
    int? JobId,
    bool IsActive,
    IReadOnlyList<int>? RoleIds,
    IReadOnlyList<int>? DepartmentIds);

public sealed record ResetUserPasswordRequest(string NewPassword);

public sealed record RoleRefDto(int Id, string Name, bool IsSystem);

public sealed record PermissionDto(int Id, string Code, string Module, string NameAr);

public sealed record PermissionOverrideDto(int PermissionId, string Code, bool IsGranted);

public sealed record UserDetailDto(
    int Id,
    string UserName,
    string FullNameAr,
    string? Mobile,
    string? Email,
    int EmployeeId,
    int JobId,
    string JobNameAr,
    bool IsActive,
    bool MustChangePassword,
    DateTime? LastLoginAt,
    IReadOnlyList<RoleRefDto> Roles,
    IReadOnlyList<DepartmentRefDto> Departments,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<PermissionOverrideDto> Overrides);

public sealed record RoleDto(
    int Id,
    string Name,
    bool IsSystem,
    int UserCount,
    IReadOnlyList<PermissionDto> Permissions);

public sealed record CreateRoleRequest(string Name, IReadOnlyList<string>? PermissionCodes);

public sealed record UpdateRoleRequest(string? Name, IReadOnlyList<string>? PermissionCodes);

public sealed record SetPermissionOverrideRequest(bool IsGranted);

public sealed record AuditLogItemDto(
    long Id,
    DateTime OccurredAt,
    int? UserId,
    string? UserName,
    byte Action,
    string ActionNameAr,
    string EntityName,
    string EntityId,
    string? Summary,
    string? IpAddress);

public sealed record AuditLogPageDto(
    IReadOnlyList<AuditLogItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);
