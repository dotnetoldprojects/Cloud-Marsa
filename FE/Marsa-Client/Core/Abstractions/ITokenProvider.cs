using Marsa.Client.Features.Auth.Models;

namespace Marsa.Client.Core.Abstractions;

public interface ITokenProvider
{
    Task<string?>       GetAccessTokenAsync();
    Task                SetSessionAsync(string accessToken, string refreshToken, LoginUser user);
    Task                ClearAsync();
    Task<bool>          IsAuthenticatedAsync();
    Task<LoginUser?>    GetCurrentUserAsync();
}
