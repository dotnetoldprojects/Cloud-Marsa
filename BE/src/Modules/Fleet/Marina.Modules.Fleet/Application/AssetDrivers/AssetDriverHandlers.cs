using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.AssetDrivers;

public sealed record GetAssetDriversQuery(int AssetId) : IQuery<IReadOnlyList<AssetDriverDto>>;

public sealed record AssignAssetDriverCommand(int ActorUserId, int AssetId, AssignAssetDriverRequest Request) : ICommand<AssetDriverDto>;

public sealed record UpdateAssetDriverCommand(int ActorUserId, int AssetId, int DriverId, UpdateAssetDriverRequest Request) : ICommand<AssetDriverDto>;

public sealed record RemoveAssetDriverCommand(int ActorUserId, int AssetId, int DriverId) : ICommand<bool>;

internal sealed class AssetDriverRow
{
    public int AssetId { get; set; }

    public string AssetName { get; set; } = string.Empty;

    public int DriverId { get; set; }

    public int DriverPartyId { get; set; }

    public string DriverTypeNameAr { get; set; } = string.Empty;

    public bool DriverIsActive { get; set; }

    public bool IsDefault { get; set; }
}

internal sealed class DriverLookupRow
{
    public int Id { get; set; }

    public int PartyId { get; set; }

    public bool IsActive { get; set; }

    public string DriverTypeNameAr { get; set; } = string.Empty;
}

internal static class AssetDriverData
{
    public static AssetDriverDto Map(AssetDriverRow row, PartySummaryDto? driver) =>
        new(
            row.AssetId,
            row.AssetName,
            row.DriverId,
            driver?.FullNameAr ?? string.Empty,
            row.DriverTypeNameAr,
            row.DriverIsActive,
            row.IsDefault);

    public static async Task<List<AssetDriverDto>> LoadForAssetAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int assetId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var rows = (await connection.QueryAsync<AssetDriverRow>(new CommandDefinition(
            """
            SELECT ad.AssetId, a.Name AS AssetName, ad.DriverId, d.PartyId AS DriverPartyId,
                   dt.NameAr AS DriverTypeNameAr, d.IsActive AS DriverIsActive, ad.IsDefault
            FROM ops.AssetDrivers ad
            INNER JOIN ops.Assets a ON a.Id = ad.AssetId
            INNER JOIN ops.Drivers d ON d.Id = ad.DriverId
            INNER JOIN ops.DriverTypes dt ON dt.Id = d.DriverTypeId
            WHERE ad.AssetId = @AssetId
            ORDER BY ad.IsDefault DESC, ad.DriverId
            """,
            new { AssetId = assetId },
            transaction,
            cancellationToken: ct))).AsList();

        var parties = await platformDirectory.GetPartiesAsync(
            rows.Select(row => row.DriverPartyId).Distinct().ToArray(), ct);

        return rows.Select(row => Map(row, parties.GetValueOrDefault(row.DriverPartyId))).ToList();
    }
}

internal sealed class GetAssetDriversHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetDriversQuery, IReadOnlyList<AssetDriverDto>>
{
    public async Task<Result<IReadOnlyList<AssetDriverDto>>> Handle(GetAssetDriversQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var assetExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Assets WHERE Id = @Id",
            new { Id = query.AssetId },
            cancellationToken: ct));
        if (assetExists == 0)
        {
            return Result<IReadOnlyList<AssetDriverDto>>.Failure(
                FleetData.NotFound("ASSET_NOT_FOUND", "الأصل غير موجود."));
        }

        var items = await AssetDriverData.LoadForAssetAsync(connection, null, query.AssetId, platformDirectory, ct);
        return Result<IReadOnlyList<AssetDriverDto>>.Success(items);
    }
}

internal sealed class AssignAssetDriverHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<AssignAssetDriverCommand, AssetDriverDto>
{
    public async Task<Result<AssetDriverDto>> Handle(AssignAssetDriverCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var asset = await connection.QuerySingleOrDefaultAsync<AssetNameRow>(new CommandDefinition(
            "SELECT Id, Name FROM ops.Assets WHERE Id = @Id",
            new { Id = command.AssetId },
            transaction,
            cancellationToken: ct));
        if (asset is null)
        {
            return Result<AssetDriverDto>.Failure(FleetData.NotFound("ASSET_NOT_FOUND", "الأصل غير موجود."));
        }

        var driver = await connection.QuerySingleOrDefaultAsync<DriverLookupRow>(new CommandDefinition(
            """
            SELECT d.Id, d.PartyId, d.IsActive, dt.NameAr AS DriverTypeNameAr
            FROM ops.Drivers d
            INNER JOIN ops.DriverTypes dt ON dt.Id = d.DriverTypeId
            WHERE d.Id = @Id
            """,
            new { Id = command.Request.DriverId },
            transaction,
            cancellationToken: ct));
        if (driver is null)
        {
            return Result<AssetDriverDto>.Failure(new Error("DRIVER_NOT_FOUND", "السائق المحدد غير موجود.", ErrorType.Validation));
        }

        if (!driver.IsActive)
        {
            return Result<AssetDriverDto>.Failure(new Error("DRIVER_INACTIVE", "لا يمكن تعيين سائق غير نشط.", ErrorType.Validation));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetDrivers WHERE AssetId = @AssetId AND DriverId = @DriverId",
            new { command.AssetId, command.Request.DriverId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<AssetDriverDto>.Failure(FleetData.Conflict(
                "ASSET_DRIVER_TAKEN", "السائق معيّن على هذا الأصل بالفعل."));
        }

        var isDefault = command.Request.IsDefault ?? false;
        if (isDefault)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE ops.AssetDrivers SET IsDefault = 0 WHERE AssetId = @AssetId",
                new { command.AssetId },
                transaction,
                cancellationToken: ct));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO ops.AssetDrivers (AssetId, DriverId, IsDefault) VALUES (@AssetId, @DriverId, @IsDefault)",
            new { command.AssetId, command.Request.DriverId, IsDefault = isDefault },
            transaction,
            cancellationToken: ct));

        var party = await platformDirectory.FindPartyAsync(driver.PartyId, ct);

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "AssetDriver",
            $"{command.AssetId}:{driver.Id}",
            $"تعيين سائق للأصل: {asset.Name} - {party?.FullNameAr ?? driver.Id.ToString(CultureInfo.InvariantCulture)}",
            ct);

        var dto = new AssetDriverDto(
            command.AssetId,
            asset.Name,
            driver.Id,
            party?.FullNameAr ?? string.Empty,
            driver.DriverTypeNameAr,
            driver.IsActive,
            isDefault);

        return Result<AssetDriverDto>.Success(dto);
    }
}

internal sealed class UpdateAssetDriverHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateAssetDriverCommand, AssetDriverDto>
{
    public async Task<Result<AssetDriverDto>> Handle(UpdateAssetDriverCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var assetExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Assets WHERE Id = @Id",
            new { Id = command.AssetId },
            transaction,
            cancellationToken: ct));
        if (assetExists == 0)
        {
            return Result<AssetDriverDto>.Failure(FleetData.NotFound("ASSET_NOT_FOUND", "الأصل غير موجود."));
        }

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetDrivers WHERE AssetId = @AssetId AND DriverId = @DriverId",
            new { command.AssetId, command.DriverId },
            transaction,
            cancellationToken: ct));
        if (exists == 0)
        {
            return Result<AssetDriverDto>.Failure(FleetData.NotFound(
                "ASSET_DRIVER_NOT_FOUND", "تعيين السائق على هذا الأصل غير موجود."));
        }

        if (command.Request.IsDefault)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE ops.AssetDrivers SET IsDefault = 0 WHERE AssetId = @AssetId AND DriverId <> @DriverId",
                new { command.AssetId, command.DriverId },
                transaction,
                cancellationToken: ct));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.AssetDrivers SET IsDefault = @IsDefault WHERE AssetId = @AssetId AND DriverId = @DriverId",
            new { command.AssetId, command.DriverId, IsDefault = command.Request.IsDefault },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "AssetDriver",
            $"{command.AssetId}:{command.DriverId}",
            command.Request.IsDefault
                ? $"تعيين السائق رقم {command.DriverId} كسائق افتراضي للأصل رقم {command.AssetId}"
                : $"إلغاء تعيين السائق رقم {command.DriverId} كسائق افتراضي للأصل رقم {command.AssetId}",
            ct);

        var row = await connection.QuerySingleAsync<AssetDriverRow>(new CommandDefinition(
            """
            SELECT ad.AssetId, a.Name AS AssetName, ad.DriverId, d.PartyId AS DriverPartyId,
                   dt.NameAr AS DriverTypeNameAr, d.IsActive AS DriverIsActive, ad.IsDefault
            FROM ops.AssetDrivers ad
            INNER JOIN ops.Assets a ON a.Id = ad.AssetId
            INNER JOIN ops.Drivers d ON d.Id = ad.DriverId
            INNER JOIN ops.DriverTypes dt ON dt.Id = d.DriverTypeId
            WHERE ad.AssetId = @AssetId AND ad.DriverId = @DriverId
            """,
            new { command.AssetId, command.DriverId },
            transaction,
            cancellationToken: ct));

        var party = await platformDirectory.FindPartyAsync(row.DriverPartyId, ct);
        return Result<AssetDriverDto>.Success(AssetDriverData.Map(row, party));
    }
}

internal sealed class RemoveAssetDriverHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<RemoveAssetDriverCommand, bool>
{
    public async Task<Result<bool>> Handle(RemoveAssetDriverCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var assetExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Assets WHERE Id = @Id",
            new { Id = command.AssetId },
            transaction,
            cancellationToken: ct));
        if (assetExists == 0)
        {
            return Result<bool>.Failure(FleetData.NotFound("ASSET_NOT_FOUND", "الأصل غير موجود."));
        }

        var affected = await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM ops.AssetDrivers WHERE AssetId = @AssetId AND DriverId = @DriverId",
            new { command.AssetId, command.DriverId },
            transaction,
            cancellationToken: ct));
        if (affected == 0)
        {
            return Result<bool>.Failure(FleetData.NotFound(
                "ASSET_DRIVER_NOT_FOUND", "تعيين السائق على هذا الأصل غير موجود."));
        }

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Delete,
            "AssetDriver",
            $"{command.AssetId}:{command.DriverId}",
            $"إلغاء تعيين السائق رقم {command.DriverId} عن الأصل رقم {command.AssetId}",
            ct);

        return Result<bool>.Success(true);
    }
}
