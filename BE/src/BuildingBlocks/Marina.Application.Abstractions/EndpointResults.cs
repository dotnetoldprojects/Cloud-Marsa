using System.Globalization;
using System.Security.Claims;
using Marina.SharedKernel;
using Microsoft.AspNetCore.Http;

namespace Marina.Application.Abstractions;

/// <summary>Shared helpers for Minimal API endpoints in every module (Problem Details + current user).</summary>
public static class EndpointResults
{
    public static IResult Problem(Error error) => Results.Problem(
        statusCode: error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        },
        title: error.Message,
        extensions: new Dictionary<string, object?> { ["code"] = error.Code });

    public static bool TryGetUserId(ClaimsPrincipal user, out int userId) =>
        int.TryParse(
            user.FindFirst("sub")?.Value,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out userId);

    public static IResult Unauthorized() => Results.Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "غير مصرح لك بهذا الإجراء.",
        extensions: new Dictionary<string, object?> { ["code"] = "UNAUTHENTICATED" });
}
