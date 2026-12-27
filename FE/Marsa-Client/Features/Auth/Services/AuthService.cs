using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Auth.Models;

namespace Marsa.Client.Features.Auth.Services;

public sealed class AuthService(IApiClient api, ITokenProvider tokenProvider)
{
    public async Task<ApiResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var result = await api.PostAsync<LoginResponse>("/api/v1/auth/login", request, ct);
        if (result.IsSuccess && result.Value is not null)
            await tokenProvider.SetSessionAsync(
                result.Value.Tokens.AccessToken,
                result.Value.Tokens.RefreshToken,
                result.Value.User);
        return result;
    }

    public async Task<ApiResult<LoginTokens>> ChangePasswordAsync(
        ChangePasswordRequest request, CancellationToken ct = default)
    {
        var result = await api.PostAsync<LoginTokens>("/api/v1/auth/change-password", request, ct);
        if (result.IsSuccess && result.Value is not null)
        {
            // الـ Backend بيصدر رموز جديدة ويصفّر MustChangePassword — نحدّث الجلسة المحلية.
            var user = await tokenProvider.GetCurrentUserAsync();
            if (user is not null)
            {
                await tokenProvider.SetSessionAsync(
                    result.Value.AccessToken,
                    result.Value.RefreshToken,
                    user with { MustChangePassword = false });
            }
        }
        return result;
    }

    public async Task LogoutAsync()
    {
        await api.PostAsync<object>("/api/v1/auth/logout");
        await tokenProvider.ClearAsync();
    }
}
