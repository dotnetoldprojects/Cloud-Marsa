using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;

namespace Marina.Modules.Fleet.Application;

internal sealed class FleetDirectory(IDbConnectionFactory connectionFactory) : IFleetDirectory
{
    public async Task<AssetTypeSummaryDto?> FindAssetTypeAsync(int assetTypeId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<AssetTypeSummaryDto>(new CommandDefinition(
            """
            SELECT Id, DepartmentId, Code, NameAr, DefaultCapacity, RequiresDriver, AllowsCompanions, IsActive
            FROM ops.AssetTypes
            WHERE Id = @Id
            """,
            new { Id = assetTypeId },
            cancellationToken: ct));
    }

    public async Task<AssetSummaryDto?> FindAssetAsync(int assetId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<AssetSummaryDto>(new CommandDefinition(
            """
            SELECT a.Id, a.AssetTypeId, t.DepartmentId, a.Name, a.Capacity, a.Status, a.IsOperated,
                   t.RequiresDriver, t.AllowsCompanions
            FROM ops.Assets a
            INNER JOIN ops.AssetTypes t ON t.Id = a.AssetTypeId
            WHERE a.Id = @Id
            """,
            new { Id = assetId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<AssetOwnershipSummaryDto>> GetActiveOwnershipsAsync(int assetId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return (await connection.QueryAsync<AssetOwnershipSummaryDto>(new CommandDefinition(
            """
            SELECT OwnerId, SharePercent, IsActive
            FROM ops.AssetOwnerships
            WHERE AssetId = @AssetId AND IsActive = 1
            ORDER BY Id
            """,
            new { AssetId = assetId },
            cancellationToken: ct))).AsList();
    }

    public async Task<DriverSummaryDto?> FindDriverAsync(int driverId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<DriverSummaryDto>(new CommandDefinition(
            "SELECT Id, PartyId, CommissionPercent, IsActive FROM ops.Drivers WHERE Id = @Id",
            new { Id = driverId },
            cancellationToken: ct));
    }

    public async Task<AssetOwnerSummaryDto?> FindAssetOwnerAsync(int ownerId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<AssetOwnerSummaryDto>(new CommandDefinition(
            "SELECT Id, PartyId FROM ops.AssetOwners WHERE Id = @Id",
            new { Id = ownerId },
            cancellationToken: ct));
    }
}
