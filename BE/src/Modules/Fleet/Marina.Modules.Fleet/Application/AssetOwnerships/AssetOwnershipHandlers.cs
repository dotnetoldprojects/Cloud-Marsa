using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.AssetOwnerships;

public sealed record GetAssetOwnershipsQuery(
    int? AssetId = null,
    int? OwnerId = null,
    bool? IsActive = null,
    int? Page = 1,
    int? PageSize = 20) : IQuery<AssetOwnershipPageDto>;

public sealed record GetAssetOwnershipByIdQuery(int Id) : IQuery<AssetOwnershipDto>;

public sealed record CreateAssetOwnershipCommand(int ActorUserId, CreateAssetOwnershipRequest Request) : ICommand<AssetOwnershipDto>;

public sealed record UpdateAssetOwnershipCommand(int ActorUserId, int OwnershipId, UpdateAssetOwnershipRequest Request) : ICommand<AssetOwnershipDto>;

internal sealed class AssetOwnershipRow
{
    public int Id { get; set; }

    public int AssetId { get; set; }

    public string AssetName { get; set; } = string.Empty;

    public int OwnerId { get; set; }

    public int OwnerPartyId { get; set; }

    public decimal SharePercent { get; set; }

    public DateTime? ContractStartDate { get; set; }

    public DateTime? ContractEndDate { get; set; }

    public DateTime? DelegationDate { get; set; }

    public bool IsActive { get; set; }
}

internal static class AssetOwnershipData
{
    private const string SelectSql = """
        SELECT o.Id, o.AssetId, a.Name AS AssetName, o.OwnerId, ow.PartyId AS OwnerPartyId,
               o.SharePercent, o.ContractStartDate, o.ContractEndDate, o.DelegationDate, o.IsActive
        FROM ops.AssetOwnerships o
        INNER JOIN ops.Assets a ON a.Id = o.AssetId
        INNER JOIN ops.AssetOwners ow ON ow.Id = o.OwnerId
        """;

    public static AssetOwnershipDto Map(AssetOwnershipRow row, PartySummaryDto? owner) =>
        new(
            row.Id,
            row.AssetId,
            row.AssetName,
            row.OwnerId,
            owner?.FullNameAr ?? string.Empty,
            row.SharePercent,
            row.ContractStartDate,
            row.ContractEndDate,
            row.DelegationDate,
            row.IsActive);

    public static async Task<AssetOwnershipRow?> LoadRowAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int ownershipId,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<AssetOwnershipRow>(new CommandDefinition(
            SelectSql + " WHERE o.Id = @Id",
            new { Id = ownershipId },
            transaction,
            cancellationToken: ct));

    public static async Task<AssetOwnershipDto> LoadDtoAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int ownershipId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var row = await LoadRowAsync(connection, transaction, ownershipId, ct)
            ?? throw new InvalidOperationException("The asset ownership could not be reloaded.");
        var owner = await platformDirectory.FindPartyAsync(row.OwnerPartyId, ct);
        return Map(row, owner);
    }

    public static Result<(decimal SharePercent, DateTime? Start, DateTime? End, DateTime? Delegation)> Validate(
        decimal? sharePercent,
        DateTime? contractStartDate,
        DateTime? contractEndDate,
        DateTime? delegationDate)
    {
        var share = decimal.Round(sharePercent ?? 100m, 2, MidpointRounding.AwayFromZero);
        if (share is < 0 or > 100)
        {
            return Result<(decimal, DateTime?, DateTime?, DateTime?)>.Failure(
                FleetData.Validation("نسبة الحصة لازم تكون بين 0 و100."));
        }

        if (!FleetData.IsPlausibleDate(contractStartDate) ||
            !FleetData.IsPlausibleDate(contractEndDate) ||
            !FleetData.IsPlausibleDate(delegationDate))
        {
            return Result<(decimal, DateTime?, DateTime?, DateTime?)>.Failure(
                FleetData.Validation("التواريخ لازم تكون بين سنة 1900 وسنة 2200."));
        }

        if (contractStartDate is not null && contractEndDate is not null &&
            contractEndDate.Value.Date < contractStartDate.Value.Date)
        {
            return Result<(decimal, DateTime?, DateTime?, DateTime?)>.Failure(
                FleetData.Validation("تاريخ نهاية العقد لا يسبق تاريخ بدايته."));
        }

        return Result<(decimal, DateTime?, DateTime?, DateTime?)>.Success(
            (share, contractStartDate?.Date, contractEndDate?.Date, delegationDate?.Date));
    }
}

internal sealed class GetAssetOwnershipsHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetOwnershipsQuery, AssetOwnershipPageDto>
{
    public async Task<Result<AssetOwnershipPageDto>> Handle(GetAssetOwnershipsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FleetData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AssetId is { } assetId)
        {
            conditions.Add("o.AssetId = @AssetId");
            parameters.Add("AssetId", assetId);
        }

        if (query.OwnerId is { } ownerId)
        {
            conditions.Add("o.OwnerId = @OwnerId");
            parameters.Add("OwnerId", ownerId);
        }

        if (query.IsActive is { } isActive)
        {
            conditions.Add("o.IsActive = @IsActive");
            parameters.Add("IsActive", isActive);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            SELECT COUNT(1)
            FROM ops.AssetOwnerships o
            INNER JOIN ops.AssetOwners ow ON ow.Id = o.OwnerId
            """ + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<AssetOwnershipRow>(new CommandDefinition(
            $"""
             SELECT o.Id, o.AssetId, a.Name AS AssetName, o.OwnerId, ow.PartyId AS OwnerPartyId,
                    o.SharePercent, o.ContractStartDate, o.ContractEndDate, o.DelegationDate, o.IsActive
             FROM ops.AssetOwnerships o
             INNER JOIN ops.Assets a ON a.Id = o.AssetId
             INNER JOIN ops.AssetOwners ow ON ow.Id = o.OwnerId
             {whereSql}
             ORDER BY o.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var parties = await platformDirectory.GetPartiesAsync(
            rows.Select(row => row.OwnerPartyId).Distinct().ToArray(), ct);
        var items = rows
            .Select(row => AssetOwnershipData.Map(row, parties.GetValueOrDefault(row.OwnerPartyId)))
            .ToList();

        return Result<AssetOwnershipPageDto>.Success(new AssetOwnershipPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetAssetOwnershipByIdHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetOwnershipByIdQuery, AssetOwnershipDto>
{
    public async Task<Result<AssetOwnershipDto>> Handle(GetAssetOwnershipByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await AssetOwnershipData.LoadRowAsync(connection, null, query.Id, ct);
        if (row is null)
        {
            return Result<AssetOwnershipDto>.Failure(FleetData.NotFound("OWNERSHIP_NOT_FOUND", "حصة الملكية غير موجودة."));
        }

        var owner = await platformDirectory.FindPartyAsync(row.OwnerPartyId, ct);
        return Result<AssetOwnershipDto>.Success(AssetOwnershipData.Map(row, owner));
    }
}

internal sealed class CreateAssetOwnershipHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<CreateAssetOwnershipCommand, AssetOwnershipDto>
{
    public async Task<Result<AssetOwnershipDto>> Handle(CreateAssetOwnershipCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = AssetOwnershipData.Validate(
            request.SharePercent, request.ContractStartDate, request.ContractEndDate, request.DelegationDate);
        if (validation.IsFailure)
        {
            return Result<AssetOwnershipDto>.Failure(validation.Error);
        }

        var (share, start, end, delegation) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var asset = await connection.QuerySingleOrDefaultAsync<AssetLookup>(new CommandDefinition(
            "SELECT Id, Name FROM ops.Assets WHERE Id = @Id",
            new { Id = request.AssetId },
            transaction,
            cancellationToken: ct));
        if (asset is null)
        {
            return Result<AssetOwnershipDto>.Failure(new Error("ASSET_NOT_FOUND", "الأصل المحدد غير موجود.", ErrorType.Validation));
        }

        var owner = await connection.QuerySingleOrDefaultAsync<AssetOwnerLookup>(new CommandDefinition(
            "SELECT Id, PartyId FROM ops.AssetOwners WHERE Id = @Id",
            new { Id = request.OwnerId },
            transaction,
            cancellationToken: ct));
        if (owner is null)
        {
            return Result<AssetOwnershipDto>.Failure(new Error("ASSET_OWNER_NOT_FOUND", "مالك الأصل المحدد غير موجود.", ErrorType.Validation));
        }

        var duplicate = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            SELECT COUNT(1)
            FROM ops.AssetOwnerships
            WHERE AssetId = @AssetId AND OwnerId = @OwnerId
              AND ((ContractStartDate = @Start) OR (ContractStartDate IS NULL AND @Start IS NULL))
            """,
            new { request.AssetId, request.OwnerId, Start = start },
            transaction,
            cancellationToken: ct));
        if (duplicate > 0)
        {
            return Result<AssetOwnershipDto>.Failure(FleetData.Conflict(
                "OWNERSHIP_DUPLICATE", "توجد حصة ملكية لنفس الأصل والمالك بنفس تاريخ البداية."));
        }

        var isActive = request.IsActive ?? true;
        if (isActive)
        {
            var activeShares = await connection.ExecuteScalarAsync<decimal>(new CommandDefinition(
                "SELECT ISNULL(SUM(SharePercent), 0) FROM ops.AssetOwnerships WHERE AssetId = @AssetId AND IsActive = 1",
                new { request.AssetId },
                transaction,
                cancellationToken: ct));
            if (activeShares + share > 100m)
            {
                return Result<AssetOwnershipDto>.Failure(FleetData.Validation(
                    "مجموع الحصص النشطة للأصل لا يمكن أن يتجاوز 100%."));
            }
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.AssetOwnerships
                (AssetId, OwnerId, SharePercent, ContractStartDate, ContractEndDate, DelegationDate, IsActive)
            OUTPUT INSERTED.Id
            VALUES (@AssetId, @OwnerId, @SharePercent, @ContractStartDate, @ContractEndDate, @DelegationDate, @IsActive)
            """,
            new
            {
                request.AssetId,
                request.OwnerId,
                SharePercent = share,
                ContractStartDate = start,
                ContractEndDate = end,
                DelegationDate = delegation,
                IsActive = isActive
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "AssetOwnership",
            id.ToString(CultureInfo.InvariantCulture),
            $"إضافة حصة ملكية للأصل: {asset.Name} ({share}%)",
            ct);

        var created = await AssetOwnershipData.LoadDtoAsync(connection, transaction, id, platformDirectory, ct);
        return Result<AssetOwnershipDto>.Success(created);
    }
}

internal sealed class UpdateAssetOwnershipHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateAssetOwnershipCommand, AssetOwnershipDto>
{
    public async Task<Result<AssetOwnershipDto>> Handle(UpdateAssetOwnershipCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = AssetOwnershipData.Validate(
            request.SharePercent, request.ContractStartDate, request.ContractEndDate, request.DelegationDate);
        if (validation.IsFailure)
        {
            return Result<AssetOwnershipDto>.Failure(validation.Error);
        }

        var (share, start, end, delegation) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await AssetOwnershipData.LoadRowAsync(connection, transaction, command.OwnershipId, ct);
        if (current is null)
        {
            return Result<AssetOwnershipDto>.Failure(FleetData.NotFound("OWNERSHIP_NOT_FOUND", "حصة الملكية غير موجودة."));
        }

        var owner = await connection.QuerySingleOrDefaultAsync<AssetOwnerLookup>(new CommandDefinition(
            "SELECT Id, PartyId FROM ops.AssetOwners WHERE Id = @Id",
            new { Id = request.OwnerId },
            transaction,
            cancellationToken: ct));
        if (owner is null)
        {
            return Result<AssetOwnershipDto>.Failure(new Error("ASSET_OWNER_NOT_FOUND", "مالك الأصل المحدد غير موجود.", ErrorType.Validation));
        }

        var duplicate = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            SELECT COUNT(1)
            FROM ops.AssetOwnerships
            WHERE AssetId = @AssetId AND OwnerId = @OwnerId AND Id <> @Id
              AND ((ContractStartDate = @Start) OR (ContractStartDate IS NULL AND @Start IS NULL))
            """,
            new { current.AssetId, request.OwnerId, Id = command.OwnershipId, Start = start },
            transaction,
            cancellationToken: ct));
        if (duplicate > 0)
        {
            return Result<AssetOwnershipDto>.Failure(FleetData.Conflict(
                "OWNERSHIP_DUPLICATE", "توجد حصة ملكية لنفس الأصل والمالك بنفس تاريخ البداية."));
        }

        var isActive = request.IsActive ?? current.IsActive;
        if (isActive)
        {
            var activeShares = await connection.ExecuteScalarAsync<decimal>(new CommandDefinition(
                """
                SELECT ISNULL(SUM(SharePercent), 0)
                FROM ops.AssetOwnerships
                WHERE AssetId = @AssetId AND IsActive = 1 AND Id <> @Id
                """,
                new { current.AssetId, Id = command.OwnershipId },
                transaction,
                cancellationToken: ct));
            if (activeShares + share > 100m)
            {
                return Result<AssetOwnershipDto>.Failure(FleetData.Validation(
                    "مجموع الحصص النشطة للأصل لا يمكن أن يتجاوز 100%."));
            }
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE ops.AssetOwnerships
            SET OwnerId = @OwnerId,
                SharePercent = @SharePercent,
                ContractStartDate = @ContractStartDate,
                ContractEndDate = @ContractEndDate,
                DelegationDate = @DelegationDate,
                IsActive = @IsActive
            WHERE Id = @Id
            """,
            new
            {
                Id = command.OwnershipId,
                request.OwnerId,
                SharePercent = share,
                ContractStartDate = start,
                ContractEndDate = end,
                DelegationDate = delegation,
                IsActive = isActive
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "AssetOwnership",
            command.OwnershipId.ToString(CultureInfo.InvariantCulture),
            $"تعديل حصة ملكية للأصل: {current.AssetName} ({share}%)",
            ct);

        var updated = await AssetOwnershipData.LoadDtoAsync(connection, transaction, command.OwnershipId, platformDirectory, ct);
        return Result<AssetOwnershipDto>.Success(updated);
    }
}

internal sealed class AssetLookup
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class AssetOwnerLookup
{
    public int Id { get; set; }

    public int PartyId { get; set; }
}
