using Marina.Application.Abstractions;
using Marina.Modules.Crm.Application;
using Marina.Modules.Crm.Application.Customers;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Crm.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Crm;

public static class CrmModule
{
    public static IServiceCollection AddCrmModule(this IServiceCollection services)
    {
        services.AddScoped<IQueryHandler<GetCustomersQuery, CustomerPageDto>, GetCustomersHandler>();
        services.AddScoped<IQueryHandler<GetCustomerByIdQuery, CustomerDto>, GetCustomerByIdHandler>();
        services.AddScoped<ICommandHandler<CreateCustomerCommand, CustomerDto>, CreateCustomerHandler>();
        services.AddScoped<ICommandHandler<UpdateCustomerCommand, CustomerDto>, UpdateCustomerHandler>();
        services.AddScoped<ICrmDirectory, CrmDirectory>();
        return services;
    }

    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder endpoints)
    {
        CustomerEndpoints.MapCustomerEndpoints(endpoints);
        return endpoints;
    }
}
