using Marina.Application.Abstractions;
using Marina.Modules.Reporting.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Reporting.Endpoints;

internal static class ReportingEndpoints
{
    public static IEndpointRouteBuilder MapReportingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var policy = PermissionPolicies.For("reports.view");
        var group = endpoints.MapGroup("/api/v1/reports").WithTags("Reports");

        group.MapGet("/account-balances", async (int? departmentId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetAccountBalancesReportQuery(departmentId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(policy).WithName("GetAccountBalancesReport");

        group.MapGet("/outstanding-invoices", async (int? departmentId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetOutstandingInvoicesReportQuery(departmentId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(policy).WithName("GetOutstandingInvoicesReport");

        group.MapGet("/owner-balances", async (int? ownerId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetOwnerBalancesReportQuery(ownerId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(policy).WithName("GetOwnerBalancesReport");

        group.MapGet("/assets", async (int? departmentId, byte? status, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetAssetsReportQuery(departmentId, status), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(policy).WithName("GetAssetsReport");

        group.MapGet("/active-mooring-contracts", async (IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetActiveMooringContractsReportQuery(), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(policy).WithName("GetActiveMooringContractsReport");

        return endpoints;
    }
}
