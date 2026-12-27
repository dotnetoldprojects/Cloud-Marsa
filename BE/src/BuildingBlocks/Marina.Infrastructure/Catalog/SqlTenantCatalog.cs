using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Marina.Infrastructure.Catalog;

public sealed record TenantRecord(
    Guid Id,
    string Code,
    string NameAr,
    string? NameEn,
    string? ConnectionStringEncrypted,
    byte Status,
    string TimeZoneId,
    string? SchemaVersion);

public interface ITenantCatalog
{
    Task<TenantRecord?> GetByCodeAsync(string code, CancellationToken ct = default);

    Task<Guid> CreateAsync(
        string code,
        string nameAr,
        string? nameEn,
        string? connectionStringEncrypted,
        string timeZoneId,
        CancellationToken ct = default);

    Task MarkActiveAsync(
        Guid tenantId,
        string? connectionStringEncrypted,
        string? schemaVersion,
        CancellationToken ct = default);

    Task UpdateStatusAsync(Guid tenantId, byte status, CancellationToken ct = default);

    Task<IReadOnlyList<TenantRecord>> ListTenantsAsync(CancellationToken ct = default);
}

public sealed class SqlTenantCatalog(IOptions<DatabaseOptions> options) : ITenantCatalog
{
    private readonly DatabaseOptions _options = options.Value;

    public async Task<TenantRecord?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        const string sql = """
            SELECT Id, Code, NameAr, NameEn, ConnectionStringEncrypted, Status, TimeZoneId, SchemaVersion
            FROM catalog.Tenants
            WHERE Code = @Code
            """;

        await using var connection = CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<TenantRecord>(
            new CommandDefinition(sql, new { Code = code }, commandTimeout: _options.CommandTimeoutSeconds, cancellationToken: ct));
    }

    public async Task<Guid> CreateAsync(
        string code,
        string nameAr,
        string? nameEn,
        string? connectionStringEncrypted,
        string timeZoneId,
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO catalog.Tenants (Code, NameAr, NameEn, ConnectionStringEncrypted, Status, TimeZoneId)
            OUTPUT INSERTED.Id
            VALUES (@Code, @NameAr, @NameEn, @ConnectionStringEncrypted, 3, @TimeZoneId)
            """;

        await using var connection = CreateConnection();
        return await connection.ExecuteScalarAsync<Guid>(
            new CommandDefinition(
                sql,
                new
                {
                    Code = code,
                    NameAr = nameAr,
                    NameEn = nameEn,
                    ConnectionStringEncrypted = connectionStringEncrypted,
                    TimeZoneId = timeZoneId
                },
                commandTimeout: _options.CommandTimeoutSeconds,
                cancellationToken: ct));
    }

    public async Task MarkActiveAsync(
        Guid tenantId,
        string? connectionStringEncrypted,
        string? schemaVersion,
        CancellationToken ct = default)
    {
        const string sql = """
            UPDATE catalog.Tenants
            SET Status = 1,
                ConnectionStringEncrypted = @ConnectionStringEncrypted,
                SchemaVersion = @SchemaVersion,
                UpdatedAt = SYSUTCDATETIME()
            WHERE Id = @Id
            """;

        await using var connection = CreateConnection();
        await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Id = tenantId,
                    ConnectionStringEncrypted = connectionStringEncrypted,
                    SchemaVersion = schemaVersion
                },
                commandTimeout: _options.CommandTimeoutSeconds,
                cancellationToken: ct));
    }

    public async Task UpdateStatusAsync(Guid tenantId, byte status, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE catalog.Tenants
            SET Status = @Status, UpdatedAt = SYSUTCDATETIME()
            WHERE Id = @Id
            """;

        await using var connection = CreateConnection();
        await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { Id = tenantId, Status = status },
                commandTimeout: _options.CommandTimeoutSeconds,
                cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TenantRecord>> ListTenantsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT Id, Code, NameAr, NameEn, ConnectionStringEncrypted, Status, TimeZoneId, SchemaVersion
            FROM catalog.Tenants
            ORDER BY CreatedAt
            """;

        await using var connection = CreateConnection();
        var rows = await connection.QueryAsync<TenantRecord>(
            new CommandDefinition(sql, commandTimeout: _options.CommandTimeoutSeconds, cancellationToken: ct));
        return rows.AsList();
    }

    private SqlConnection CreateConnection() => new(_options.BuildConnectionString(_options.CatalogDatabase));
}
