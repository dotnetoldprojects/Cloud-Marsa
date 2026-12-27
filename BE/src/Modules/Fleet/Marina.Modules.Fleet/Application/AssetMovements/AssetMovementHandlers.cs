using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.AssetMovements;

public sealed record GetAssetMovementsQuery(
    int? Page = 1,
    int? PageSize = 20,
    int? AssetId = null,
    byte? Direction = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null) : IQuery<AssetMovementPageDto>;

public sealed record GetAssetMovementByIdQuery(int Id) : IQuery<AssetMovementDto>;

public sealed record CreateAssetMovementCommand(int ActorUserId, CreateAssetMovementRequest Request) : ICommand<AssetMovementDto>;

internal sealed class AssetMovementRow
{
    public int Id { get; set; }

    public int AssetId { get; set; }

    public string AssetName { get; set; } = string.Empty;

    public byte Direction { get; set; }

    public DateTime MovedAt { get; set; }

    public decimal? CounterReading { get; set; }

    public string? PersonName { get; set; }

    public string? Reason { get; set; }

    public int? RecordedBy { get; set; }
}

internal static class AssetMovementData
{
    private const string SelectSql = """
        SELECT m.Id, m.AssetId, a.Name AS AssetName, m.Direction, m.MovedAt,
               m.CounterReading, m.PersonName, m.Reason, m.RecordedBy
        FROM ops.AssetMovements m
        INNER JOIN ops.Assets a ON a.Id = m.AssetId
        """;

    public static AssetMovementDto Map(AssetMovementRow row) =>
        new(
            row.Id,
            row.AssetId,
            row.AssetName,
            row.Direction,
            row.MovedAt,
            row.CounterReading,
            row.PersonName,
            row.Reason,
            row.RecordedBy);

    public static async Task<AssetMovementDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int movementId,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<AssetMovementRow>(new CommandDefinition(
            SelectSql + " WHERE m.Id = @Id",
            new { Id = movementId },
            transaction,
            cancellationToken: ct));

        return row is null ? null : Map(row);
    }
}

internal sealed class GetAssetMovementsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetAssetMovementsQuery, AssetMovementPageDto>
{
    public async Task<Result<AssetMovementPageDto>> Handle(GetAssetMovementsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FleetData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AssetId is { } assetId)
        {
            conditions.Add("m.AssetId = @AssetId");
            parameters.Add("AssetId", assetId);
        }

        if (query.Direction is { } direction)
        {
            conditions.Add("m.Direction = @Direction");
            parameters.Add("Direction", direction);
        }

        if (query.FromUtc is { } fromUtc)
        {
            conditions.Add("m.MovedAt >= @FromUtc");
            parameters.Add("FromUtc", fromUtc);
        }

        if (query.ToUtc is { } toUtc)
        {
            conditions.Add("m.MovedAt <= @ToUtc");
            parameters.Add("ToUtc", toUtc);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetMovements m" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<AssetMovementRow>(new CommandDefinition(
            $"""
             SELECT m.Id, m.AssetId, a.Name AS AssetName, m.Direction, m.MovedAt,
                    m.CounterReading, m.PersonName, m.Reason, m.RecordedBy
             FROM ops.AssetMovements m
             INNER JOIN ops.Assets a ON a.Id = m.AssetId
             {whereSql}
             ORDER BY m.MovedAt DESC, m.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        return Result<AssetMovementPageDto>.Success(new AssetMovementPageDto(
            rows.Select(AssetMovementData.Map).ToList(), page, pageSize, totalCount));
    }
}

internal sealed class GetAssetMovementByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetAssetMovementByIdQuery, AssetMovementDto>
{
    public async Task<Result<AssetMovementDto>> Handle(GetAssetMovementByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var movement = await AssetMovementData.LoadAsync(connection, null, query.Id, ct);

        return movement is null
            ? Result<AssetMovementDto>.Failure(FleetData.NotFound("MOVEMENT_NOT_FOUND", "حركة الأصل غير موجودة."))
            : Result<AssetMovementDto>.Success(movement);
    }
}

internal sealed class CreateAssetMovementHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IClock clock)
    : ICommandHandler<CreateAssetMovementCommand, AssetMovementDto>
{
    public async Task<Result<AssetMovementDto>> Handle(CreateAssetMovementCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (request.Direction is not (1 or 2))
        {
            return Result<AssetMovementDto>.Failure(FleetData.Validation(
                "اتجاه الحركة لازم يكون 1 (خروج) أو 2 (دخول)."));
        }

        var movedAt = request.MovedAt ?? clock.UtcNow;
        if (!FleetData.IsPlausibleDate(movedAt))
        {
            return Result<AssetMovementDto>.Failure(FleetData.Validation(
                "تاريخ ووقت الحركة لازم يكون بين سنة 1900 وسنة 2200."));
        }

        if (request.CounterReading is < 0 or > 999_999_999_999_999.99m)
        {
            return Result<AssetMovementDto>.Failure(FleetData.Validation(
                "قراءة العداد لازم تكون 0 أو أكثر."));
        }

        var personName = FleetData.OptionalText(request.PersonName, 150, "اسم الشخص");
        if (personName.Error is not null)
        {
            return Result<AssetMovementDto>.Failure(personName.Error);
        }

        var reason = FleetData.OptionalText(request.Reason, 250, "سبب الحركة");
        if (reason.Error is not null)
        {
            return Result<AssetMovementDto>.Failure(reason.Error);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var asset = await connection.QuerySingleOrDefaultAsync<AssetNameRow>(new CommandDefinition(
            "SELECT Id, Name FROM ops.Assets WHERE Id = @Id",
            new { Id = request.AssetId },
            transaction,
            cancellationToken: ct));
        if (asset is null)
        {
            return Result<AssetMovementDto>.Failure(new Error(
                "ASSET_NOT_FOUND", "الأصل المحدد غير موجود.", ErrorType.Validation));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.AssetMovements (AssetId, Direction, MovedAt, CounterReading, PersonName, Reason, RecordedBy)
            OUTPUT INSERTED.Id
            VALUES (@AssetId, @Direction, @MovedAt, @CounterReading, @PersonName, @Reason, @RecordedBy)
            """,
            new
            {
                request.AssetId,
                request.Direction,
                MovedAt = movedAt,
                request.CounterReading,
                PersonName = personName.Value,
                Reason = reason.Value,
                RecordedBy = command.ActorUserId
            },
            transaction,
            cancellationToken: ct));

        var directionLabel = request.Direction == 1 ? "خروج" : "دخول";
        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "AssetMovement",
            id.ToString(CultureInfo.InvariantCulture),
            $"تسجيل حركة {directionLabel} للأصل: {asset.Name}",
            ct);

        var created = await AssetMovementData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created asset movement could not be reloaded.");

        return Result<AssetMovementDto>.Success(created);
    }
}
