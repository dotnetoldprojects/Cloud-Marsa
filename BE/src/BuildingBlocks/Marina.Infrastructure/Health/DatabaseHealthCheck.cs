using Marina.Infrastructure.Catalog;
using Marina.Infrastructure.Security;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Marina.Infrastructure.Health;

public sealed class DatabaseHealthCheck(
    IOptions<DatabaseOptions> databaseOptions,
    IOptions<ProvisioningOptions> provisioningOptions,
    ITenantCatalog catalog,
    TenantConnectionStringProtector protector) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var dbOptions = databaseOptions.Value;

            await ProbeAsync(dbOptions.BuildConnectionString(dbOptions.CatalogDatabase), cancellationToken);

            var tenant = await catalog.GetByCodeAsync(
                provisioningOptions.Value.DefaultTenant.Code,
                cancellationToken);

            if (tenant is null || tenant.Status != 1)
            {
                return HealthCheckResult.Unhealthy("Default tenant is not active in the catalog.");
            }

            var tenantConnectionString = !string.IsNullOrWhiteSpace(tenant.ConnectionStringEncrypted)
                ? protector.Unprotect(tenant.ConnectionStringEncrypted)
                : dbOptions.BuildConnectionString(dbOptions.BuildTenantDatabaseName(tenant.Code));

            await ProbeAsync(tenantConnectionString, cancellationToken);

            return HealthCheckResult.Healthy("Catalog and tenant databases are reachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database health check failed.", ex);
        }
    }

    private static async Task ProbeAsync(string connectionString, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(ct);
    }
}
