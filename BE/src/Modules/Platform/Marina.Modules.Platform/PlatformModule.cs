using Marina.Application.Abstractions;
using Marina.Modules.Platform.Application;
using Marina.Modules.Platform.Application.Departments;
using Marina.Modules.Platform.Application.Departments.GetDepartments;
using Marina.Modules.Platform.Application.Documents.CreateDocument;
using Marina.Modules.Platform.Application.Documents.DeleteDocument;
using Marina.Modules.Platform.Application.Documents.GetDocumentById;
using Marina.Modules.Platform.Application.Documents.GetDocuments;
using Marina.Modules.Platform.Application.Documents.UpdateDocument;
using Marina.Modules.Platform.Application.DocumentTypes;
using Marina.Modules.Platform.Application.Parties.CreateParty;
using Marina.Modules.Platform.Application.Parties.GetParties;
using Marina.Modules.Platform.Application.Parties.GetPartyById;
using Marina.Modules.Platform.Application.Parties.UpdateParty;
using Marina.Modules.Platform.Application.TaxRates;
using Marina.Modules.Platform.Application.TenantSettings;
using Marina.Modules.Platform.Contracts;
using Marina.Modules.Platform.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Platform;

public static class PlatformModule
{
    public static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        services.AddScoped<IPlatformDirectory, PlatformDirectory>();

        // Departments
        services.AddScoped<IQueryHandler<GetDepartmentsQuery, IReadOnlyList<DepartmentDto>>, GetDepartmentsHandler>();
        services.AddScoped<ICommandHandler<CreateDepartmentCommand, DepartmentDto>, CreateDepartmentHandler>();
        services.AddScoped<ICommandHandler<UpdateDepartmentCommand, DepartmentDto>, UpdateDepartmentHandler>();

        // Parties
        services.AddScoped<IQueryHandler<GetPartiesQuery, PartyPageDto>, GetPartiesHandler>();
        services.AddScoped<IQueryHandler<GetPartyByIdQuery, PartyDto>, GetPartyByIdHandler>();
        services.AddScoped<ICommandHandler<CreatePartyCommand, PartyDto>, CreatePartyHandler>();
        services.AddScoped<ICommandHandler<UpdatePartyCommand, PartyDto>, UpdatePartyHandler>();

        // Documents
        services.AddScoped<IQueryHandler<GetDocumentsQuery, DocumentPageDto>, GetDocumentsHandler>();
        services.AddScoped<IQueryHandler<GetDocumentByIdQuery, DocumentDto>, GetDocumentByIdHandler>();
        services.AddScoped<ICommandHandler<CreateDocumentCommand, DocumentDto>, CreateDocumentHandler>();
        services.AddScoped<ICommandHandler<UpdateDocumentCommand, DocumentDto>, UpdateDocumentHandler>();
        services.AddScoped<ICommandHandler<DeleteDocumentCommand, bool>, DeleteDocumentHandler>();

        // Reference data: document types + tax rates
        services.AddScoped<IQueryHandler<GetDocumentTypesQuery, IReadOnlyList<DocumentTypeDto>>, GetDocumentTypesHandler>();
        services.AddScoped<ICommandHandler<CreateDocumentTypeCommand, DocumentTypeDto>, CreateDocumentTypeHandler>();
        services.AddScoped<ICommandHandler<UpdateDocumentTypeCommand, DocumentTypeDto>, UpdateDocumentTypeHandler>();
        services.AddScoped<IQueryHandler<GetTaxRatesQuery, IReadOnlyList<TaxRateDto>>, GetTaxRatesHandler>();
        services.AddScoped<ICommandHandler<CreateTaxRateCommand, TaxRateDto>, CreateTaxRateHandler>();
        services.AddScoped<ICommandHandler<UpdateTaxRateCommand, TaxRateDto>, UpdateTaxRateHandler>();

        // Tenant settings
        services.AddScoped<IQueryHandler<GetTenantSettingsQuery, TenantSettingsDto>, GetTenantSettingsHandler>();
        services.AddScoped<ICommandHandler<UpdateTenantSettingsCommand, TenantSettingsDto>, UpdateTenantSettingsHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapDepartmentEndpoints();
        endpoints.MapPartyEndpoints();
        endpoints.MapDocumentEndpoints();
        endpoints.MapReferenceDataEndpoints();
        endpoints.MapTenantSettingsEndpoints();
        return endpoints;
    }
}
