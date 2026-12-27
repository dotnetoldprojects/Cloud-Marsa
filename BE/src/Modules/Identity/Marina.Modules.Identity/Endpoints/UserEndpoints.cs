using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Application.Users.CreateUser;
using Marina.Modules.Identity.Application.Users.GetUserById;
using Marina.Modules.Identity.Application.Users.GetUsers;
using Marina.Modules.Identity.Application.Users.RemovePermissionOverride;
using Marina.Modules.Identity.Application.Users.ResetUserPassword;
using Marina.Modules.Identity.Application.Users.SetPermissionOverride;
using Marina.Modules.Identity.Application.Users.UpdateUser;
using Marina.Modules.Identity.Contracts;
using Marina.Modules.Identity.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Identity.Endpoints;

internal static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/identity/users").WithTags("Identity");
        var viewPolicy = PermissionPolicyProvider.PolicyName("users.view");
        var managePolicy = PermissionPolicyProvider.PolicyName("users.manage");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetUsersQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetUsers")
            .WithSummary("قائمة المستخدمين مع أدوارهم (تتطلب صلاحية users.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetUserByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetUserById")
            .WithSummary("تفاصيل مستخدم: الأدوار والإدارات والصلاحيات الفعّالة والاستثناءات.");

        group.MapPost("/", async (
                CreateUserRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new CreateUserCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/identity/users/{result.Value.Id}", result.Value)
                    : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateUser")
            .WithSummary("إنشاء مستخدم جديد (الصلاحية users.manage). كلمة المرور مؤقتة ويلزم تغييرها عند أول دخول.");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateUserRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdateUserCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateUser")
            .WithSummary("تحديث بيانات المستخدم وأدواره وإداراته وحالة التفعيل (الصلاحية users.manage).");

        group.MapPost("/{id:int}/reset-password", async (
                int id,
                ResetUserPasswordRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(
                    new ResetUserPasswordCommand(actorId, id, request.NewPassword), ct);
                return result.IsSuccess ? Results.NoContent() : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("ResetUserPassword")
            .WithSummary("إعادة تعيين كلمة مرور المستخدم وإلزامه بتغييرها وإلغاء جلساته (الصلاحية users.manage).");

        group.MapPut("/{id:int}/permissions/{code}", async (
                int id,
                string code,
                SetPermissionOverrideRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(
                    new SetUserPermissionOverrideCommand(actorId, id, code, request.IsGranted), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("SetUserPermissionOverride")
            .WithSummary("منح (IsGranted=true) أو منع (IsGranted=false) صلاحية استثنائية لمستخدم — المنع يفوز (الصلاحية users.manage).");

        group.MapDelete("/{id:int}/permissions/{code}", async (
                int id,
                string code,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!AuthEndpoints.TryGetUserId(user, out var actorId))
                {
                    return AuthEndpoints.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(
                    new RemoveUserPermissionOverrideCommand(actorId, id, code), ct);
                return result.IsSuccess ? Results.NoContent() : AuthEndpoints.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("RemoveUserPermissionOverride")
            .WithSummary("إزالة استثناء صلاحية لمستخدم (الصلاحية users.manage).");

        return endpoints;
    }
}
