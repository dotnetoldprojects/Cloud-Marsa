using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Application.Customers;
using Marina.Modules.Crm.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Crm.Endpoints;

internal static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/customers").WithTags("Customers");
        var viewPolicy = PermissionPolicies.For("customers.view");
        var managePolicy = PermissionPolicies.For("customers.manage");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                string? search,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetCustomersQuery(page, pageSize, search), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetCustomers")
            .WithSummary("قائمة العملاء مع بحث وترقيم صفحات (customers.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetCustomerByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetCustomerById")
            .WithSummary("تفاصيل عميل (customers.view).");

        group.MapPost("/", async (
                CreateCustomerRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateCustomerCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/customers/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateCustomer")
            .WithSummary("تسجيل عميل جديد من شخص موجود (customers.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateCustomerRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateCustomerCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateCustomer")
            .WithSummary("تعديل ملاحظات عميل (customers.manage).");

        return endpoints;
    }
}
