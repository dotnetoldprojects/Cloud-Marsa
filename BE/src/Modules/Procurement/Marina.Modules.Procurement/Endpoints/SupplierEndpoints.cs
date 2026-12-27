using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Procurement.Application.Suppliers;
using Marina.Modules.Procurement.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Procurement.Endpoints;

internal static class SupplierEndpoints
{
    public static IEndpointRouteBuilder MapSupplierEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/suppliers").WithTags("Suppliers");
        var viewPolicy = PermissionPolicies.For("suppliers.view");
        var managePolicy = PermissionPolicies.For("suppliers.manage");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                string? search,
                bool? isActive,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetSuppliersQuery(page, pageSize, search, isActive), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetSuppliers")
            .WithSummary("قائمة الموردين مع بحث وفلترة وترقيم صفحات (suppliers.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetSupplierByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetSupplierById")
            .WithSummary("تفاصيل مورد (suppliers.view).");

        group.MapPost("/", async (
                CreateSupplierRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateSupplierCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/suppliers/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateSupplier")
            .WithSummary("تسجيل مورد جديد من شخص موجود مع أيام السداد (suppliers.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateSupplierRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateSupplierCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateSupplier")
            .WithSummary("تعديل بيانات مورد (أيام السداد/الملاحظات/التفعيل) (suppliers.manage).");

        return endpoints;
    }
}
