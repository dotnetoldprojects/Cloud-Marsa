using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Marina.Modules.Identity.Web;

/// <summary>
/// When the access token still says the user must change the password (mcp=1), every /api endpoint
/// except the password-change flow is blocked until the password is replaced.
/// </summary>
public sealed class MustChangePasswordMiddleware(RequestDelegate next)
{
    private static readonly PathString[] AllowedPaths =
    [
        new("/api/v1/auth/change-password"),
        new("/api/v1/auth/me"),
        new("/api/v1/auth/logout")
    ];

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true &&
            context.User.FindFirst("mcp")?.Value == "1" &&
            context.Request.Path.StartsWithSegments("/api") &&
            !AllowedPaths.Any(allowed => context.Request.Path.StartsWithSegments(allowed)))
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "يجب تغيير كلمة المرور قبل متابعة استخدام النظام.",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4"
            };
            problem.Extensions["code"] = "PASSWORD_CHANGE_REQUIRED";
            problem.Extensions["traceId"] = context.TraceIdentifier;

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(problem, cancellationToken: context.RequestAborted);
            return;
        }

        await next(context);
    }
}
