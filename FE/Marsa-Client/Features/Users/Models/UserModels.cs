namespace Marsa.Client.Features.Users.Models;

public sealed record UserDto(
    int Id, string UserName, string FullNameAr,
    bool IsActive, bool MustChangePassword, DateTime? LastLoginAt,
    IReadOnlyList<string> Roles);

public sealed record RoleDto(int Id, string Name, bool IsSystem, int UserCount);
