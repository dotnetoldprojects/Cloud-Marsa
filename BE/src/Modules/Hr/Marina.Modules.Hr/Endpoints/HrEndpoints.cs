using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Hr.Application.Employees.CreateEmployee;
using Marina.Modules.Hr.Application.Employees.GetEmployeeById;
using Marina.Modules.Hr.Application.Employees.GetEmployees;
using Marina.Modules.Hr.Application.Employees.UpdateEmployee;
using Marina.Modules.Hr.Application.Jobs;
using Marina.Modules.Hr.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Hr.Endpoints;

internal static class HrEndpoints
{
    public static IEndpointRouteBuilder MapHrEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var viewPolicy = PermissionPolicies.For("employees.view");
        var managePolicy = PermissionPolicies.For("employees.manage");

        var jobs = endpoints.MapGroup("/api/v1/jobs").WithTags("Jobs");

        jobs.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetJobsQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization()
            .WithName("GetJobs")
            .WithSummary("قائمة الوظائف.");

        jobs.MapPost("/", async (
                CreateJobRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateJobCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/jobs/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateJob")
            .WithSummary("إضافة وظيفة جديدة (employees.manage).");

        jobs.MapPut("/{id:int}", async (
                int id,
                UpdateJobRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateJobCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateJob")
            .WithSummary("تعديل وظيفة (employees.manage).");

        var employees = endpoints.MapGroup("/api/v1/employees").WithTags("Employees");

        employees.MapGet("/", async (
                int? page,
                int? pageSize,
                string? search,
                int? jobId,
                int? departmentId,
                bool? activeOnly,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetEmployeesQuery(page, pageSize, search, jobId, departmentId, activeOnly), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetEmployees")
            .WithSummary("قائمة الموظفين مع بحث وفلترة (وظيفة/قسم/نشط) وترقيم صفحات (employees.view).");

        employees.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetEmployeeByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetEmployeeById")
            .WithSummary("تفاصيل موظف (employees.view).");

        employees.MapPost("/", async (
                CreateEmployeeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateEmployeeCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/employees/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateEmployee")
            .WithSummary("إضافة موظف جديد مرتبط بشخص (Platform) ووظيفة، مع الراتب والبدلات (employees.manage).");

        employees.MapPut("/{id:int}", async (
                int id,
                UpdateEmployeeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateEmployeeCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateEmployee")
            .WithSummary("تعديل بيانات موظف (الوظيفة/القسم/الراتب/تاريخ انتهاء الخدمة) (employees.manage).");

        return endpoints;
    }
}
