using Marina.Application.Abstractions;
using Marina.Infrastructure.Auditing;
using Marina.Infrastructure.Catalog;
using Marina.Infrastructure.Health;
using Marina.Infrastructure.Messaging;
using Marina.Infrastructure.Migrations;
using Marina.Infrastructure.Security;
using Marina.Infrastructure.Tenancy;
using Marina.SharedKernel;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Marina.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<ProvisioningOptions>(configuration.GetSection(ProvisioningOptions.SectionName));
        services.Configure<TenancyOptions>(configuration.GetSection(TenancyOptions.SectionName));

        var keysPath = configuration["DataProtection:KeysPath"] ?? "App_Data/keys";
        if (!Path.IsPathRooted(keysPath))
        {
            keysPath = Path.Combine(environment.ContentRootPath, keysPath);
        }

        services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
            .SetApplicationName("MarinaERP");

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<TenantConnectionStringProtector>();
        services.AddSingleton<ITenantCatalog, SqlTenantCatalog>();
        services.AddSingleton<IDatabaseMigrator, DatabaseMigrator>();

        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<IDbConnectionFactory, TenantConnectionFactory>();
        services.AddScoped<IUnitOfWork, DapperUnitOfWork>();
        services.AddScoped<IAuditLogWriter, SqlAuditLogWriter>();
        services.AddScoped<IDocumentSequenceService, SqlDocumentSequenceService>();
        services.AddScoped<IOutboxWriter, SqlOutboxWriter>();
        services.AddScoped<IDataScope, SqlDataScope>();
        services.AddHostedService<OutboxProcessor>();
        services.AddScoped<IDispatcher, Dispatcher>();
        services.AddScoped<ITenantProvisioner, TenantProvisioner>();

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

        return services;
    }
}
