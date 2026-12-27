using Marsa.Client.Core.Models;

namespace Marsa.Client.Core.Exceptions;

public sealed class ApiException(ApiError error) : Exception(error.Message)
{
    public ApiError Error { get; } = error;
}
