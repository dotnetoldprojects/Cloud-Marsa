using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Application.Permissions.GetPermissions;
using Marina.Modules.Identity.Application.Roles.CreateRole;
using Marina.Modules.Identity.Application.Roles.DeleteRole;
using Marina.Modules.Identity.Application.Roles.GetRoles;
using Marina.Modules.Identity.Application.Roles.UpdateRole;
using Marina.Modules.Identity.Contracts;
using Marina.Modules.Identity.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Identity.Endpoints;

internal static class RoleEndpoints
{
    public static IEndpointRouteBuilder MapRoleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/identity/roles").WithTags("Identity");
        var viewPolicy = PermissionPolicyProvider.PolicyName("users.view");
        var managePolicy = PermissionPolicyProvider.PolicyName("roles.manage");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetRolesQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetRoles")
            .WithSummary("قائمة الأدوار مع صلاحياتها وعدد المستخدمين في كل دور.");

        group.MapPost("/", async (
                CreateRoleRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new CreateRoleCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/identity/roles/{result.Value.Id}", result.Value)
                    : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateRole")
            .WithSummary("إنشاء دور جديد وتحديد صلاحياته (الصلاحية roles.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateRoleRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdateRoleCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateRole")
            .WithSummary("تعديل اسم دور غير نظامي أو استبدال صلاحيات أي دور ما عدا Admin (الصلاحية roles.manage).");

        group.MapDelete("/{id:int}", async (
                int id,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new DeleteRoleCommand(actorId, id), ct);
                return result.IsSuccess ? Results.NoContent() : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("DeleteRole")
            .WithSummary("حذف دور غير نظامي غير مرتبط بمستخدمين (الصلاحية roles.manage).");

        endpoints.MapGet("/api/v1/identity/permissions", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetPermissionsQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithTags("Identity")
            .WithName("GetPermissions")
            .WithSummary("كتالوج الصلاحيات (47 صلاحية) لتحديد صلاحيات الأدوار.");

        return endpoints;
    }
}
