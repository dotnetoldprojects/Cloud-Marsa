using System.Data.Common;
using Marina.Application.Abstractions;
using Microsoft.Data.SqlClient;

namespace Marina.Infrastructure.Tenancy;

internal sealed class TenantConnectionFactory(TenantContext tenantContext) : IDbConnectionFactory
{
    public string ConnectionString => tenantContext.IsResolved
        ? tenantContext.ConnectionString
        : throw new InvalidOperationException("Tenant context has not been resolved for this request.");

    public async Task<DbConnection> OpenAsync(CancellationToken ct = default)
    {
        var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(ct);
        return connection;
    }
}
