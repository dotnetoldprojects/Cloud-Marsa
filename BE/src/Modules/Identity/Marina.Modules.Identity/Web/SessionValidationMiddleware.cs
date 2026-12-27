using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Marina.Modules.Identity.Web;

/// <summary>
/// Lightweight per-request session check for authorized endpoints: the access token stays compact,
/// but a token whose TokenVersion no longer matches the user (logout-all, deactivation, password
/// reset/change, role or permission changes) is rejected immediately instead of waiting for expiry.
/// </summary>
public sealed class SessionValidationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IDbConnectionFactory connectionFactory)
    {
        if (context.User.Identity?.IsAuthenticated != true ||
            context.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is null)
        {
            await next(context);
            return;
        }

        if (!int.TryParse(context.User.FindFirst("sub")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var userId) ||
            !int.TryParse(context.User.FindFirst("ver")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tokenVersion))
        {
            await RejectAsync(context);
            return;
        }

        await using var connection = await connectionFactory.OpenAsync(context.RequestAborted);
        var current = await connection.QuerySingleOrDefaultAsync<SessionStateRow>(new CommandDefinition(
            "SELECT IsActive, TokenVersion FROM sec.Users WHERE Id = @Id",
            new { Id = userId },
            cancellationToken: context.RequestAborted));

        if (current is null || !current.IsActive || current.TokenVersion != tokenVersion)
        {
            await RejectAsync(context);
            return;
        }

        await next(context);
    }

    private static Task RejectAsync(HttpContext context) =>
        AuthProblems.WriteAsync(
            context,
            StatusCodes.Status401Unauthorized,
            "SESSION_REVOKED",
            "انتهت صلاحية الجلسة أو تم إلغاؤها. سجّل الدخول من جديد.");

    private sealed class SessionStateRow
    {
        public bool IsActive { get; set; }

        public int TokenVersion { get; set; }
    }
}
