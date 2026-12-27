using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Auth;

internal interface IAuthService
{
    Task<Result<LoginResponse>> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct);

    Task<Result<LoginResponse>> RefreshAsync(RefreshRequest request, string? ipAddress, CancellationToken ct);

    Task<Result<AuthUserDto>> GetProfileAsync(int userId, CancellationToken ct);

    Task<Result<AuthTokensDto>> ChangePasswordAsync(
        int userId,
        ChangePasswordRequest request,
        string? ipAddress,
        CancellationToken ct);

    Task<Result<bool>> LogoutAsync(int userId, LogoutRequest request, string? ipAddress, CancellationToken ct);
}
