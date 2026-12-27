using Marina.Application.Abstractions;
using Marina.Modules.Procurement.Application;
using Marina.Modules.Procurement.Application.Suppliers;
using Marina.Modules.Procurement.Contracts;
using Marina.Modules.Procurement.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Procurement;

public static class ProcurementModule
{
    public static IServiceCollection AddProcurementModule(this IServiceCollection services)
    {
        services.AddScoped<IQueryHandler<GetSuppliersQuery, SupplierPageDto>, GetSuppliersHandler>();
        services.AddScoped<IQueryHandler<GetSupplierByIdQuery, SupplierDto>, GetSupplierByIdHandler>();
        services.AddScoped<ICommandHandler<CreateSupplierCommand, SupplierDto>, CreateSupplierHandler>();
        services.AddScoped<ICommandHandler<UpdateSupplierCommand, SupplierDto>, UpdateSupplierHandler>();
        services.AddScoped<IProcurementDirectory, ProcurementDirectory>();
        return services;
    }

    public static IEndpointRouteBuilder MapProcurementEndpoints(this IEndpointRouteBuilder endpoints)
    {
        SupplierEndpoints.MapSupplierEndpoints(endpoints);
        return endpoints;
    }
}
