using System.Data.Common;

namespace Marina.Application.Abstractions;

public interface IUnitOfWork : IAsyncDisposable
{
    DbConnection Connection { get; }

    DbTransaction? Transaction { get; }

    Task BeginAsync(CancellationToken ct = default);

    Task CommitAsync(CancellationToken ct = default);

    Task RollbackAsync(CancellationToken ct = default);
}

/// <summary>Opens connections only against the current tenant's database.</summary>
public interface IDbConnectionFactory
{
    string ConnectionString { get; }

    Task<DbConnection> OpenAsync(CancellationToken ct = default);
}

public interface ITenantContext
{
    bool IsResolved { get; }

    Guid TenantId { get; }

    string Code { get; }

    string NameAr { get; }

    string? NameEn { get; }

    string TimeZoneId { get; }
}

public sealed record TenantSeedContext(
    Guid TenantId,
    string TenantCode,
    string TenantNameAr,
    string TenantNameEn,
    string ConnectionString);

/// <summary>Runs after the tenant database migrations; must be idempotent.</summary>
public interface ITenantSeedStep
{
    int Order { get; }

    Task SeedAsync(TenantSeedContext context, CancellationToken ct = default);
}
