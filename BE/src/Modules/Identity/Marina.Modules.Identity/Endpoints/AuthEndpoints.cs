using System.Globalization;
using System.Security.Claims;
using Marina.Modules.Identity.Application.Auth;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Identity.Endpoints;

internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/login", async (
                LoginRequest request,
                HttpContext httpContext,
                IAuthService auth,
                CancellationToken ct) =>
            {
                var result = await auth.LoginAsync(request, GetIp(httpContext), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : ToProblem(result.Error);
            })
            .AllowAnonymous()
            .WithName("Login")
            .WithSummary("تسجيل الدخول: يرجع Access Token و Refresh Token وبيانات المستخدم.");

        group.MapPost("/refresh", async (
                RefreshRequest request,
                HttpContext httpContext,
                IAuthService auth,
                CancellationToken ct) =>
            {
                var result = await auth.RefreshAsync(request, GetIp(httpContext), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : ToProblem(result.Error);
            })
            .AllowAnonymous()
            .WithName("RefreshTokens")
            .WithSummary("تجديد الجلسة باستخدام Refresh Token مع تدوير الرمز (Rotation).");

        group.MapGet("/me", async (
                ClaimsPrincipal user,
                IAuthService auth,
                CancellationToken ct) =>
            {
                if (!TryGetUserId(user, out var userId))
                {
                    return UnauthorizedProblem();
                }

                var result = await auth.GetProfileAsync(userId, ct);
                return result.IsSuccess ? Results.Ok(result.Value) : ToProblem(result.Error);
            })
            .RequireAuthorization()
            .WithName("GetCurrentUser")
            .WithSummary("بيانات المستخدم الحالي: الأدوار والصلاحيات والإدارات.");

        group.MapPost("/change-password", async (
                ChangePasswordRequest request,
                ClaimsPrincipal user,
                HttpContext httpContext,
                IAuthService auth,
                CancellationToken ct) =>
            {
                if (!TryGetUserId(user, out var userId))
                {
                    return UnauthorizedProblem();
                }

                var result = await auth.ChangePasswordAsync(userId, request, GetIp(httpContext), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : ToProblem(result.Error);
            })
            .RequireAuthorization()
            .WithName("ChangePassword")
            .WithSummary("تغيير كلمة المرور الحالية وإصدار رموز جديدة وإلغاء الرموز القديمة.");

        group.MapPost("/logout", async (
                LogoutRequest? request,
                ClaimsPrincipal user,
                HttpContext httpContext,
                IAuthService auth,
                CancellationToken ct) =>
            {
                if (!TryGetUserId(user, out var userId))
                {
                    return UnauthorizedProblem();
                }

                var result = await auth.LogoutAsync(userId, request ?? new LogoutRequest(null), GetIp(httpContext), ct);
                return result.IsSuccess ? Results.NoContent() : ToProblem(result.Error);
            })
            .RequireAuthorization()
            .WithName("Logout")
            .WithSummary("تسجيل الخروج: إلغاء رمز التحديث الحالي أو كل أجهزة المستخدم.");

        return endpoints;
    }

    internal static IResult ToProblem(Error error) => Results.Problem(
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

    private static string? GetIp(HttpContext context) => context.Connection.RemoteIpAddress?.ToString();

    internal static bool TryGetUserId(ClaimsPrincipal principal, out int userId) =>
        int.TryParse(
            principal.FindFirst("sub")?.Value,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out userId);

    internal static IResult UnauthorizedProblem() => Results.Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "المستخدم غير مصادق عليه.",
        extensions: new Dictionary<string, object?> { ["code"] = "UNAUTHENTICATED" });
}
