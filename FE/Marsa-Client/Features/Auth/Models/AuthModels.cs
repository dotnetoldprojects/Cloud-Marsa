namespace Marsa.Client.Features.Auth.Models;

public sealed record LoginRequest(string Username, string Password, string? TenantCode = null);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record LoginResponse(
    LoginTokens Tokens,
    LoginUser User);

public sealed record LoginTokens(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    DateTime RefreshTokenExpiresAtUtc);

public sealed record LoginUser(
    int Id,
    string UserName,
    string FullNameAr,
    bool MustChangePassword,
    string[] Roles,
    string[] Permissions,
    LoginDepartment[] Departments);

public sealed record LoginDepartment(int Id, string Code, string NameAr);
