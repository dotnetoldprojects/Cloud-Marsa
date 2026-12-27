using Marina.Application.Abstractions;
using Marina.Modules.Hr.Application;
using Marina.Modules.Hr.Application.Employees.CreateEmployee;
using Marina.Modules.Hr.Application.Employees.GetEmployeeById;
using Marina.Modules.Hr.Application.Employees.GetEmployees;
using Marina.Modules.Hr.Application.Employees.UpdateEmployee;
using Marina.Modules.Hr.Application.Jobs;
using Marina.Modules.Hr.Contracts;
using Marina.Modules.Hr.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Hr;

public static class HrModule
{
    public static IServiceCollection AddHrModule(this IServiceCollection services)
    {
        services.AddScoped<IHrDirectory, HrDirectory>();

        services.AddScoped<IQueryHandler<GetJobsQuery, IReadOnlyList<JobDto>>, GetJobsHandler>();
        services.AddScoped<ICommandHandler<CreateJobCommand, JobDto>, CreateJobHandler>();
        services.AddScoped<ICommandHandler<UpdateJobCommand, JobDto>, UpdateJobHandler>();

        services.AddScoped<IQueryHandler<GetEmployeesQuery, EmployeePageDto>, GetEmployeesHandler>();
        services.AddScoped<IQueryHandler<GetEmployeeByIdQuery, EmployeeDto>, GetEmployeeByIdHandler>();
        services.AddScoped<ICommandHandler<CreateEmployeeCommand, EmployeeDto>, CreateEmployeeHandler>();
        services.AddScoped<ICommandHandler<UpdateEmployeeCommand, EmployeeDto>, UpdateEmployeeHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapHrEndpoints(this IEndpointRouteBuilder endpoints)
    {
        HrEndpoints.MapHrEndpoints(endpoints);
        return endpoints;
    }
}
