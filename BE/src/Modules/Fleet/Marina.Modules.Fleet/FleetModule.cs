using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Application;
using Marina.Modules.Fleet.Application.AssetDrivers;
using Marina.Modules.Fleet.Application.AssetMovements;
using Marina.Modules.Fleet.Application.AssetOwners;
using Marina.Modules.Fleet.Application.AssetOwnerships;
using Marina.Modules.Fleet.Application.Assets;
using Marina.Modules.Fleet.Application.AssetTypes;
using Marina.Modules.Fleet.Application.Drivers;
using Marina.Modules.Fleet.Application.DriverTypes;
using Marina.Modules.Fleet.Application.Maintenance;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Fleet.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Fleet;

public static class FleetModule
{
    public static IServiceCollection AddFleetModule(this IServiceCollection services)
    {
        // Asset types
        services.AddScoped<IQueryHandler<GetAssetTypesQuery, IReadOnlyList<AssetTypeDto>>, GetAssetTypesHandler>();
        services.AddScoped<ICommandHandler<CreateAssetTypeCommand, AssetTypeDto>, CreateAssetTypeHandler>();
        services.AddScoped<ICommandHandler<UpdateAssetTypeCommand, AssetTypeDto>, UpdateAssetTypeHandler>();

        // Assets
        services.AddScoped<IQueryHandler<GetAssetsQuery, AssetPageDto>, GetAssetsHandler>();
        services.AddScoped<IQueryHandler<GetAssetByIdQuery, AssetDto>, GetAssetByIdHandler>();
        services.AddScoped<ICommandHandler<CreateAssetCommand, AssetDto>, CreateAssetHandler>();
        services.AddScoped<ICommandHandler<UpdateAssetCommand, AssetDto>, UpdateAssetHandler>();

        // Asset owners
        services.AddScoped<IQueryHandler<GetAssetOwnersQuery, AssetOwnerPageDto>, GetAssetOwnersHandler>();
        services.AddScoped<IQueryHandler<GetAssetOwnerByIdQuery, AssetOwnerDto>, GetAssetOwnerByIdHandler>();
        services.AddScoped<ICommandHandler<CreateAssetOwnerCommand, AssetOwnerDto>, CreateAssetOwnerHandler>();
        services.AddScoped<ICommandHandler<UpdateAssetOwnerCommand, AssetOwnerDto>, UpdateAssetOwnerHandler>();

        // Asset ownerships
        services.AddScoped<IQueryHandler<GetAssetOwnershipsQuery, AssetOwnershipPageDto>, GetAssetOwnershipsHandler>();
        services.AddScoped<IQueryHandler<GetAssetOwnershipByIdQuery, AssetOwnershipDto>, GetAssetOwnershipByIdHandler>();
        services.AddScoped<ICommandHandler<CreateAssetOwnershipCommand, AssetOwnershipDto>, CreateAssetOwnershipHandler>();
        services.AddScoped<ICommandHandler<UpdateAssetOwnershipCommand, AssetOwnershipDto>, UpdateAssetOwnershipHandler>();

        // Driver types
        services.AddScoped<IQueryHandler<GetDriverTypesQuery, IReadOnlyList<DriverTypeDto>>, GetDriverTypesHandler>();
        services.AddScoped<ICommandHandler<CreateDriverTypeCommand, DriverTypeDto>, CreateDriverTypeHandler>();
        services.AddScoped<ICommandHandler<UpdateDriverTypeCommand, DriverTypeDto>, UpdateDriverTypeHandler>();

        // Drivers
        services.AddScoped<IQueryHandler<GetDriversQuery, DriverPageDto>, GetDriversHandler>();
        services.AddScoped<IQueryHandler<GetDriverByIdQuery, DriverDto>, GetDriverByIdHandler>();
        services.AddScoped<ICommandHandler<CreateDriverCommand, DriverDto>, CreateDriverHandler>();
        services.AddScoped<ICommandHandler<UpdateDriverCommand, DriverDto>, UpdateDriverHandler>();

        // Driver guarantors
        services.AddScoped<IQueryHandler<GetDriverGuarantorsQuery, IReadOnlyList<DriverGuarantorDto>>, GetDriverGuarantorsHandler>();
        services.AddScoped<ICommandHandler<CreateDriverGuarantorCommand, DriverGuarantorDto>, CreateDriverGuarantorHandler>();
        services.AddScoped<ICommandHandler<DeleteDriverGuarantorCommand, bool>, DeleteDriverGuarantorHandler>();

        // Asset drivers
        services.AddScoped<IQueryHandler<GetAssetDriversQuery, IReadOnlyList<AssetDriverDto>>, GetAssetDriversHandler>();
        services.AddScoped<ICommandHandler<AssignAssetDriverCommand, AssetDriverDto>, AssignAssetDriverHandler>();
        services.AddScoped<ICommandHandler<UpdateAssetDriverCommand, AssetDriverDto>, UpdateAssetDriverHandler>();
        services.AddScoped<ICommandHandler<RemoveAssetDriverCommand, bool>, RemoveAssetDriverHandler>();

        // Asset movements
        services.AddScoped<IQueryHandler<GetAssetMovementsQuery, AssetMovementPageDto>, GetAssetMovementsHandler>();
        services.AddScoped<IQueryHandler<GetAssetMovementByIdQuery, AssetMovementDto>, GetAssetMovementByIdHandler>();
        services.AddScoped<ICommandHandler<CreateAssetMovementCommand, AssetMovementDto>, CreateAssetMovementHandler>();

        // Maintenance records
        services.AddScoped<IQueryHandler<GetMaintenanceRecordsQuery, MaintenanceRecordPageDto>, GetMaintenanceRecordsHandler>();
        services.AddScoped<IQueryHandler<GetMaintenanceRecordByIdQuery, MaintenanceRecordDto>, GetMaintenanceRecordByIdHandler>();
        services.AddScoped<ICommandHandler<CreateMaintenanceRecordCommand, MaintenanceRecordDto>, CreateMaintenanceRecordHandler>();
        services.AddScoped<ICommandHandler<UpdateMaintenanceRecordCommand, MaintenanceRecordDto>, UpdateMaintenanceRecordHandler>();

        services.AddScoped<IFleetDirectory, FleetDirectory>();

        return services;
    }

    public static IEndpointRouteBuilder MapFleetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        FleetEndpoints.MapFleetEndpoints(endpoints);
        return endpoints;
    }
}
