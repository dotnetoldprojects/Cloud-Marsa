using Marsa.Client.Core.Models;

namespace Marsa.Client.Core.Abstractions;

/// <summary>Wrapper موحد لكل HTTP calls — لا يُستدعى HttpClient مباشرة خارج Infrastructure.</summary>
public interface IApiClient
{
    Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken ct = default);
    Task<ApiResult<T>> PostAsync<T>(string url, object? body = null, CancellationToken ct = default);
    Task<ApiResult<T>> PutAsync<T>(string url, object? body = null, CancellationToken ct = default);
    Task<ApiResult<bool>> DeleteAsync(string url, CancellationToken ct = default);
    Task<ApiResult<T>> PatchAsync<T>(string url, object? body = null, CancellationToken ct = default);
}
