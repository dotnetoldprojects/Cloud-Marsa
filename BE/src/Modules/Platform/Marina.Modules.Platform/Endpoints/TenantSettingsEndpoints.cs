using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Application.TenantSettings;
using Marina.Modules.Platform.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Platform.Endpoints;

internal static class TenantSettingsEndpoints
{
    public static IEndpointRouteBuilder MapTenantSettingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/tenant-settings").WithTags("TenantSettings");
        var managePolicy = PermissionPolicies.For("settings.manage");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetTenantSettingsQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization()
            .WithName("GetTenantSettings")
            .WithSummary("بيانات الشركة والإعدادات العامة للمستأجر الحالي.");

        group.MapPut("/", async (
                UpdateTenantSettingsRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdateTenantSettingsCommand(actorId, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateTenantSettings")
            .WithSummary("تحديث بيانات الشركة (الاسم، السجل التجاري، الرقم الضريبي، العملة، المنطقة الزمنية، الأسعار شاملة الضريبة) (settings.manage).");

        return endpoints;
    }
}
