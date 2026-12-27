using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Platform.Contracts;

namespace Marina.Modules.Crm.Application;

internal sealed class CrmDirectory(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory) : ICrmDirectory
{
    private sealed record CustomerRow(int Id, int PartyId, string? Notes);

    public async Task<CustomerDto?> FindCustomerAsync(int customerId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<CustomerRow>(new CommandDefinition(
            "SELECT Id, PartyId, Notes FROM crm.Customers WHERE Id = @Id",
            new { Id = customerId },
            cancellationToken: ct));
        if (row is null)
        {
            return null;
        }

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return new CustomerDto(
            row.Id,
            row.PartyId,
            party?.FullNameAr ?? string.Empty,
            party?.Mobile,
            party?.Email,
            party?.NationalId,
            party?.IsActive ?? false,
            row.Notes);
    }
}
