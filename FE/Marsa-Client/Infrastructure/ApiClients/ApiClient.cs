using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using System.Net.Http.Json;
using System.Text.Json;

namespace Marsa.Client.Infrastructure.ApiClients;

internal sealed class ApiClient(HttpClient http) : IApiClient
{
    private static readonly JsonSerializerOptions _opts = new(JsonSerializerDefaults.Web);

    public async Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken ct = default)
    {
        try
        {
            var response = await http.GetAsync(url, ct);
            return await ReadResultAsync<T>(response, ct);
        }
        catch (Exception ex) { return Failure<T>(ex); }
    }

    public async Task<ApiResult<T>> PostAsync<T>(string url, object? body = null, CancellationToken ct = default)
    {
        try
        {
            var response = await http.PostAsJsonAsync(url, body, _opts, ct);
            return await ReadResultAsync<T>(response, ct);
        }
        catch (Exception ex) { return Failure<T>(ex); }
    }

    public async Task<ApiResult<T>> PutAsync<T>(string url, object? body = null, CancellationToken ct = default)
    {
        try
        {
            var response = await http.PutAsJsonAsync(url, body, _opts, ct);
            return await ReadResultAsync<T>(response, ct);
        }
        catch (Exception ex) { return Failure<T>(ex); }
    }

    public async Task<ApiResult<bool>> DeleteAsync(string url, CancellationToken ct = default)
    {
        try
        {
            var response = await http.DeleteAsync(url, ct);
            return response.IsSuccessStatusCode
                ? ApiResult<bool>.Success(true)
                : await ReadResultAsync<bool>(response, ct);
        }
        catch (Exception ex) { return Failure<bool>(ex); }
    }

    public async Task<ApiResult<T>> PatchAsync<T>(string url, object? body = null, CancellationToken ct = default)
    {
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Patch, url)
            {
                Content = JsonContent.Create(body, options: _opts)
            };
            var response = await http.SendAsync(request, ct);
            return await ReadResultAsync<T>(response, ct);
        }
        catch (Exception ex) { return Failure<T>(ex); }
    }

    private static async Task<ApiResult<T>> ReadResultAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            if (response.Content.Headers.ContentLength == 0)
                return ApiResult<T>.Success(default!);
            var value = await response.Content.ReadFromJsonAsync<T>(_opts, ct);
            return ApiResult<T>.Success(value!);
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        ApiError error;
        try
        {
            var problem = JsonSerializer.Deserialize<ProblemDetailsEnvelope>(body, _opts);
            error = new ApiError
            {
                Code = problem?.Extensions?.GetValueOrDefault("code")?.ToString()
                       ?? response.StatusCode.ToString(),
                Message = problem?.Detail ?? problem?.Title ?? response.StatusCode.ToString(),
                TraceId = problem?.Extensions?.GetValueOrDefault("traceId")?.ToString()
            };
        }
        catch
        {
            error = new ApiError { Code = response.StatusCode.ToString(), Message = body };
        }
        return ApiResult<T>.Failure(error);
    }

    private static ApiResult<T> Failure<T>(Exception ex) =>
        ApiResult<T>.Failure(new ApiError { Code = "CLIENT_ERROR", Message = ex.Message });

    private sealed class ProblemDetailsEnvelope
    {
        public string? Title { get; set; }
        public string? Detail { get; set; }
        public Dictionary<string, object>? Extensions { get; set; }
    }
}
