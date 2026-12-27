using Marina.Application.Abstractions;
using Marina.Modules.Identity.Application.Audit.GetAuditLogs;
using Marina.Modules.Identity.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Identity.Endpoints;

internal static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/identity/audit-logs", async (
                int? page,
                int? pageSize,
                int? userId,
                byte? action,
                string? entityName,
                DateTime? fromUtc,
                DateTime? toUtc,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetAuditLogsQuery(
                        page ?? 1,
                        pageSize ?? 20,
                        userId,
                        action,
                        entityName,
                        fromUtc,
                        toUtc),
                    ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(PermissionPolicyProvider.PolicyName("audit.view"))
            .WithTags("Identity")
            .WithName("GetAuditLogs")
            .WithSummary("سجل المراجعة (الأحدث أولًا) مع فلاتر page/pageSize/userId/action/entityName/fromUtc/toUtc — يتطلب صلاحية audit.view.");

        return endpoints;
    }
}
