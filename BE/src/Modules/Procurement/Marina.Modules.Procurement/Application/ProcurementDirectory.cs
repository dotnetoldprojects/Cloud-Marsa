using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Procurement.Contracts;

namespace Marina.Modules.Procurement.Application;

internal sealed class ProcurementDirectory(IDbConnectionFactory connectionFactory) : IProcurementDirectory
{
    public async Task<SupplierSummaryDto?> FindSupplierAsync(int supplierId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<SupplierSummaryDto>(new CommandDefinition(
            "SELECT Id, PartyId, IsActive FROM [proc].Suppliers WHERE Id = @Id",
            new { Id = supplierId },
            cancellationToken: ct));
    }
}
