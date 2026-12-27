namespace Marina.Modules.Identity.Contracts;

public sealed record LoginRequest(string UserName, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string? RefreshToken, bool AllDevices = false);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record AuthTokensDto(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    DateTime RefreshTokenExpiresAtUtc);

public sealed record DepartmentRefDto(int Id, string Code, string NameAr);

public sealed record AuthUserDto(
    int Id,
    string UserName,
    string FullNameAr,
    bool MustChangePassword,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<DepartmentRefDto> Departments);

public sealed record LoginResponse(AuthTokensDto Tokens, AuthUserDto User);

public sealed record UserListItemDto(
    int Id,
    string UserName,
    string FullNameAr,
    bool IsActive,
    bool MustChangePassword,
    DateTime? LastLoginAt,
    IReadOnlyList<string> Roles);
