using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;

namespace Marina.Modules.Platform.Application;

internal sealed class PlatformDirectory(IDbConnectionFactory connectionFactory) : IPlatformDirectory
{
    private const string PartyColumns =
        "Id, PartyKind, FullNameAr, FullNameEn, NationalId, Mobile, Email, IsActive";

    public async Task<PartySummaryDto?> FindPartyAsync(int partyId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<PartySummaryDto>(new CommandDefinition(
            $"SELECT {PartyColumns} FROM core.Parties WHERE Id = @Id",
            new { Id = partyId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyDictionary<int, PartySummaryDto>> GetPartiesAsync(
        IReadOnlyCollection<int> partyIds,
        CancellationToken ct = default)
    {
        var ids = partyIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<int, PartySummaryDto>();
        }

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = await connection.QueryAsync<PartySummaryDto>(new CommandDefinition(
            $"SELECT {PartyColumns} FROM core.Parties WHERE Id IN @Ids",
            new { Ids = ids },
            cancellationToken: ct));

        return rows.ToDictionary(party => party.Id);
    }

    public async Task<IReadOnlyList<int>> SearchPartyIdsAsync(string search, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return [];
        }

        await using var connection = await connectionFactory.OpenAsync(ct);
        var term = "%" + PlatformData.EscapeLike(search.Trim()) + "%";
        var ids = await connection.QueryAsync<int>(new CommandDefinition(
            """
            SELECT Id
            FROM core.Parties
            WHERE FullNameAr LIKE @Search ESCAPE '\'
               OR FullNameEn LIKE @Search ESCAPE '\'
               OR NationalId LIKE @Search ESCAPE '\'
               OR Mobile LIKE @Search ESCAPE '\'
               OR Email LIKE @Search ESCAPE '\'
            """,
            new { Search = term },
            cancellationToken: ct));

        return ids.AsList();
    }

    public async Task<DepartmentDto?> FindDepartmentAsync(int departmentId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<DepartmentDto>(new CommandDefinition(
            "SELECT Id, Code, NameAr, NameEn, IsActive FROM core.Departments WHERE Id = @Id",
            new { Id = departmentId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyDictionary<int, DepartmentDto>> GetDepartmentsAsync(
        IReadOnlyCollection<int> departmentIds,
        CancellationToken ct = default)
    {
        var ids = departmentIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<int, DepartmentDto>();
        }

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = await connection.QueryAsync<DepartmentDto>(new CommandDefinition(
            "SELECT Id, Code, NameAr, NameEn, IsActive FROM core.Departments WHERE Id IN @Ids",
            new { Ids = ids },
            cancellationToken: ct));

        return rows.ToDictionary(department => department.Id);
    }

    public async Task<IReadOnlyList<TaxRateDto>> GetTaxRatesAsync(CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = await connection.QueryAsync<TaxRateDto>(new CommandDefinition(
            "SELECT Id, RTRIM(Code) AS Code, NameAr, RatePercent, IsActive FROM core.TaxRates WHERE IsActive = 1 ORDER BY Id",
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<TenantSettingsDto?> GetTenantSettingsAsync(CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<TenantSettingsDto>(new CommandDefinition(
            """
            SELECT Id, CompanyNameAr, CompanyNameEn, TaxRegistrationNo, CommercialRegistrationNo,
                   NationalAddress, Phone, Email, CurrencyCode, TimeZoneId, PricesIncludeTax, UpdatedAt
            FROM core.TenantSettings
            WHERE Id = 1
            """,
            cancellationToken: ct));
    }
}
