using Marina.Application.Abstractions;
using Marina.Modules.Platform.Application.Departments;
using Marina.Modules.Platform.Application.Departments.GetDepartments;
using Marina.Modules.Platform.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Platform.Endpoints;

internal static class DepartmentEndpoints
{
    public static IEndpointRouteBuilder MapDepartmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/departments").WithTags("Departments");
        var managePolicy = PermissionPolicies.For("settings.manage");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetDepartmentsQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization()
            .WithName("GetDepartments")
            .WithSummary("قائمة أقسام الشركة (القوارب / الدباب البحري).");

        group.MapPost("/", async (
                CreateDepartmentRequest request,
                System.Security.Claims.ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new CreateDepartmentCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/departments/{result.Value.Id}", result.Value)
                    : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateDepartment")
            .WithSummary("إنشاء قسم جديد (يتطلب settings.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateDepartmentRequest request,
                System.Security.Claims.ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdateDepartmentCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateDepartment")
            .WithSummary("تعديل قسم (يتطلب settings.manage).");

        return endpoints;
    }
}
