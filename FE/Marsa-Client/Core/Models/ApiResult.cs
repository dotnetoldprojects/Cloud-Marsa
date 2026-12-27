namespace Marsa.Client.Core.Models;

/// <summary>موديل موحد لكل الردود من الـ API — يعكس Result&lt;T&gt; في الـ Backend.</summary>
public sealed class ApiResult<T>
{
    public bool IsSuccess { get; init; }
    public T? Value { get; init; }
    public ApiError? Error { get; init; }

    public static ApiResult<T> Success(T value) => new() { IsSuccess = true, Value = value };
    public static ApiResult<T> Failure(ApiError error) => new() { IsSuccess = false, Error = error };
}

public sealed class ApiError
{
    public string Code { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? TraceId { get; init; }
    public Dictionary<string, string[]>? ValidationErrors { get; init; }
}

public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int Total { get; init; }
    public bool HasNextPage => Page * PageSize < Total;
}
