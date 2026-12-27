using Marina.Application.Abstractions;
using Marina.Modules.Reporting.Application;
using Marina.Modules.Reporting.Contracts;
using Marina.Modules.Reporting.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Modules.Reporting;

public static class ReportingModule
{
    public static IServiceCollection AddReportingModule(this IServiceCollection services)
    {
        services.AddScoped<IQueryHandler<GetAccountBalancesReportQuery, IReadOnlyList<AccountBalanceReportDto>>, GetAccountBalancesReportHandler>();
        services.AddScoped<IQueryHandler<GetOutstandingInvoicesReportQuery, IReadOnlyList<OutstandingInvoiceReportDto>>, GetOutstandingInvoicesReportHandler>();
        services.AddScoped<IQueryHandler<GetOwnerBalancesReportQuery, IReadOnlyList<OwnerBalanceReportDto>>, GetOwnerBalancesReportHandler>();
        services.AddScoped<IQueryHandler<GetAssetsReportQuery, IReadOnlyList<AssetOverviewReportDto>>, GetAssetsReportHandler>();
        services.AddScoped<IQueryHandler<GetActiveMooringContractsReportQuery, IReadOnlyList<ActiveMooringContractReportDto>>, GetActiveMooringContractsReportHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapReportingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ReportingEndpoints.MapReportingEndpoints(endpoints);
        return endpoints;
    }
}
