using Blazored.LocalStorage;
using Marsa.Client.Core.Abstractions;
using Marsa.Client.Features.Auth.Models;

namespace Marsa.Client.Infrastructure.Storage;

internal sealed class LocalTokenProvider(ILocalStorageService storage) : ITokenProvider
{
    private const string AccessKey  = "marsa_access";
    private const string RefreshKey = "marsa_refresh";
    private const string UserKey    = "marsa_user";

    public async Task<string?> GetAccessTokenAsync() =>
        await storage.GetItemAsStringAsync(AccessKey);

    public async Task SetSessionAsync(string accessToken, string refreshToken, LoginUser user)
    {
        await storage.SetItemAsStringAsync(AccessKey,  accessToken);
        await storage.SetItemAsStringAsync(RefreshKey, refreshToken);
        await storage.SetItemAsync(UserKey, user);
    }

    public async Task ClearAsync()
    {
        await storage.RemoveItemAsync(AccessKey);
        await storage.RemoveItemAsync(RefreshKey);
        await storage.RemoveItemAsync(UserKey);
    }

    public async Task<bool> IsAuthenticatedAsync() =>
        !string.IsNullOrEmpty(await GetAccessTokenAsync());

    public async Task<LoginUser?> GetCurrentUserAsync() =>
        await storage.GetItemAsync<LoginUser>(UserKey);
}
