using Dapper;
using Marina.Application.Abstractions;
using Marina.Infrastructure.Catalog;
using Marina.Infrastructure.Migrations;
using Marina.Infrastructure.Security;
using Marina.SharedKernel;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Marina.Infrastructure.Tenancy;

public sealed record ProvisionedTenant(
    Guid Id,
    string Code,
    string NameAr,
    string SchemaVersion,
    bool Created);

public interface ITenantProvisioner
{
    /// <summary>
    /// Idempotent: ensures the catalog DB exists and is migrated, creates the tenant DB if missing,
    /// applies pending migrations, runs seed steps and marks the tenant active.
    /// </summary>
    Task<ProvisionedTenant> EnsureTenantAsync(
        string code,
        string nameAr,
        string? nameEn,
        string timeZoneId,
        CancellationToken ct = default);

    Task<ProvisionedTenant> EnsureDefaultTenantAsync(CancellationToken ct = default);
}

public sealed class TenantProvisioner(
    ITenantCatalog catalog,
    IDatabaseMigrator migrator,
    TenantConnectionStringProtector protector,
    IEnumerable<ITenantSeedStep> seedSteps,
    IOptions<DatabaseOptions> databaseOptions,
    IOptions<ProvisioningOptions> provisioningOptions,
    IClock clock,
    ILogger<TenantProvisioner> logger) : ITenantProvisioner
{
    public Task<ProvisionedTenant> EnsureDefaultTenantAsync(CancellationToken ct = default)
    {
        var tenant = provisioningOptions.Value.DefaultTenant;
        return EnsureTenantAsync(tenant.Code, tenant.NameAr, tenant.NameEn, tenant.TimeZoneId, ct);
    }

    public async Task<ProvisionedTenant> EnsureTenantAsync(
        string code,
        string nameAr,
        string? nameEn,
        string timeZoneId,
        CancellationToken ct = default)
    {
        var options = databaseOptions.Value;

        // 1. Catalog database + catalog migrations
        await migrator.EnsureDatabaseExistsAsync(options.CatalogDatabase, ct);
        await migrator.MigrateCatalogAsync(ct);

        // 2. Register tenant row if missing
        var tenant = await catalog.GetByCodeAsync(code, ct);
        var created = tenant is null;
        var databaseName = options.BuildTenantDatabaseName(code);
        var connectionString = options.BuildConnectionString(databaseName);

        if (tenant is null)
        {
            var tenantId = await catalog.CreateAsync(
                code,
                nameAr,
                nameEn,
                protector.Protect(connectionString),
                timeZoneId,
                ct);
            tenant = new TenantRecord(tenantId, code, nameAr, nameEn, null, 3, timeZoneId, null);
            logger.LogInformation("Registered new tenant {TenantCode} ({TenantId}).", code, tenantId);
        }
        else if (!string.IsNullOrWhiteSpace(tenant.ConnectionStringEncrypted))
        {
            connectionString = protector.Unprotect(tenant.ConnectionStringEncrypted);
        }

        // 3. Create tenant database if missing then apply pending migrations
        await migrator.EnsureDatabaseExistsAsync(databaseName, ct);
        await migrator.MigrateTenantAsync(connectionString, ct);

        // 4. Keep tenant display data in sync (TenantSettings singleton)
        await UpdateTenantSettingsAsync(connectionString, nameAr, nameEn, timeZoneId, ct);

        // 5. Idempotent seed steps (e.g. first admin user)
        var seedContext = new TenantSeedContext(
            tenant.Id,
            code,
            nameAr,
            nameEn ?? nameAr,
            connectionString);

        foreach (var step in seedSteps.OrderBy(s => s.Order))
        {
            await step.SeedAsync(seedContext, ct);
        }

        // 6. Mark active + record schema version
        var schemaVersion = migrator.LatestTenantVersion;
        await catalog.MarkActiveAsync(tenant.Id, protector.Protect(connectionString), schemaVersion, ct);

        logger.LogInformation(
            "Tenant {TenantCode} is ready. Database={Database}, SchemaVersion={SchemaVersion}, Created={Created}.",
            code, databaseName, schemaVersion, created);

        return new ProvisionedTenant(tenant.Id, code, nameAr, schemaVersion, created);
    }

    private async Task UpdateTenantSettingsAsync(
        string connectionString,
        string nameAr,
        string? nameEn,
        string timeZoneId,
        CancellationToken ct)
    {
        const string sql = """
            UPDATE core.TenantSettings
            SET CompanyNameAr = @NameAr,
                CompanyNameEn = @NameEn,
                TimeZoneId = @TimeZoneId,
                UpdatedAt = SYSUTCDATETIME()
            WHERE Id = 1
            """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { NameAr = nameAr, NameEn = nameEn, TimeZoneId = timeZoneId },
                cancellationToken: ct));

        _ = clock; // reserved for deterministic audit timestamps in later phases
    }
}
