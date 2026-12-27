using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.Maintenance;

public sealed record GetMaintenanceRecordsQuery(
    int? Page = 1,
    int? PageSize = 20,
    int? AssetId = null,
    bool? OpenOnly = null) : IQuery<MaintenanceRecordPageDto>;

public sealed record GetMaintenanceRecordByIdQuery(int Id) : IQuery<MaintenanceRecordDto>;

public sealed record CreateMaintenanceRecordCommand(int ActorUserId, CreateMaintenanceRecordRequest Request) : ICommand<MaintenanceRecordDto>;

public sealed record UpdateMaintenanceRecordCommand(int ActorUserId, int MaintenanceId, UpdateMaintenanceRecordRequest Request)
    : ICommand<MaintenanceRecordDto>;

internal sealed class MaintenanceRow
{
    public int Id { get; set; }

    public int AssetId { get; set; }

    public string AssetName { get; set; } = string.Empty;

    public DateTime StartedOn { get; set; }

    public DateTime? CompletedOn { get; set; }

    public string? Notes { get; set; }

    public int? CreatedBy { get; set; }
}

internal static class MaintenanceData
{
    public static MaintenanceRecordDto Map(MaintenanceRow row) =>
        new(
            row.Id,
            row.AssetId,
            row.AssetName,
            row.StartedOn,
            row.CompletedOn,
            row.Notes,
            row.CreatedBy,
            row.CompletedOn is null);

    public static async Task<MaintenanceRecordDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int maintenanceId,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<MaintenanceRow>(new CommandDefinition(
            """
            SELECT m.Id, m.AssetId, a.Name AS AssetName, m.StartedOn, m.CompletedOn, m.Notes, m.CreatedBy
            FROM ops.MaintenanceRecords m
            INNER JOIN ops.Assets a ON a.Id = m.AssetId
            WHERE m.Id = @Id
            """,
            new { Id = maintenanceId },
            transaction,
            cancellationToken: ct));

        return row is null ? null : Map(row);
    }

    public static Error? ValidateDates(DateTime startedOn, DateTime? completedOn, string? notes)
    {
        if (!FleetData.IsPlausibleDate(startedOn) || !FleetData.IsPlausibleDate(completedOn))
        {
            return FleetData.Validation("تواريخ الصيانة لازم تكون بين سنة 1900 وسنة 2200.");
        }

        if (completedOn is not null && completedOn.Value.Date < startedOn.Date)
        {
            return FleetData.Validation("تاريخ انتهاء الصيانة لا يسبق تاريخ بدايتها.");
        }

        if (notes is not null && notes.Trim().Length > 500)
        {
            return FleetData.Validation("ملاحظات الصيانة طويلة جدًا (500 حرف كحد أقصى).");
        }

        return null;
    }
}

internal sealed class GetMaintenanceRecordsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetMaintenanceRecordsQuery, MaintenanceRecordPageDto>
{
    public async Task<Result<MaintenanceRecordPageDto>> Handle(GetMaintenanceRecordsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FleetData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AssetId is { } assetId)
        {
            conditions.Add("m.AssetId = @AssetId");
            parameters.Add("AssetId", assetId);
        }

        if (query.OpenOnly is { } openOnly)
        {
            conditions.Add(openOnly ? "m.CompletedOn IS NULL" : "m.CompletedOn IS NOT NULL");
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.MaintenanceRecords m" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<MaintenanceRow>(new CommandDefinition(
            $"""
             SELECT m.Id, m.AssetId, a.Name AS AssetName, m.StartedOn, m.CompletedOn, m.Notes, m.CreatedBy
             FROM ops.MaintenanceRecords m
             INNER JOIN ops.Assets a ON a.Id = m.AssetId
             {whereSql}
             ORDER BY m.StartedOn DESC, m.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        return Result<MaintenanceRecordPageDto>.Success(new MaintenanceRecordPageDto(
            rows.Select(MaintenanceData.Map).ToList(), page, pageSize, totalCount));
    }
}

internal sealed class GetMaintenanceRecordByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetMaintenanceRecordByIdQuery, MaintenanceRecordDto>
{
    public async Task<Result<MaintenanceRecordDto>> Handle(GetMaintenanceRecordByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var record = await MaintenanceData.LoadAsync(connection, null, query.Id, ct);

        return record is null
            ? Result<MaintenanceRecordDto>.Failure(FleetData.NotFound("MAINTENANCE_NOT_FOUND", "سجل الصيانة غير موجود."))
            : Result<MaintenanceRecordDto>.Success(record);
    }
}

internal sealed class CreateMaintenanceRecordHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IClock clock)
    : ICommandHandler<CreateMaintenanceRecordCommand, MaintenanceRecordDto>
{
    public async Task<Result<MaintenanceRecordDto>> Handle(CreateMaintenanceRecordCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var startedOn = (request.StartedOn ?? clock.UtcNow).Date;
        var completedOn = request.CompletedOn?.Date;

        var validationError = MaintenanceData.ValidateDates(startedOn, completedOn, request.Notes);
        if (validationError is not null)
        {
            return Result<MaintenanceRecordDto>.Failure(validationError);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var assetExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Assets WHERE Id = @Id",
            new { Id = request.AssetId },
            transaction,
            cancellationToken: ct));
        if (assetExists == 0)
        {
            return Result<MaintenanceRecordDto>.Failure(new Error(
                "ASSET_NOT_FOUND", "الأصل المحدد غير موجود.", ErrorType.Validation));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.MaintenanceRecords (AssetId, StartedOn, CompletedOn, Notes, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES (@AssetId, @StartedOn, @CompletedOn, @Notes, @CreatedBy)
            """,
            new
            {
                request.AssetId,
                StartedOn = startedOn,
                CompletedOn = completedOn,
                Notes = FleetData.NormalizeOptional(request.Notes),
                CreatedBy = command.ActorUserId
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "MaintenanceRecord",
            id.ToString(CultureInfo.InvariantCulture),
            $"تسجيل صيانة للأصل رقم {request.AssetId}",
            ct);

        var created = await MaintenanceData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created maintenance record could not be reloaded.");

        return Result<MaintenanceRecordDto>.Success(created);
    }
}

internal sealed class UpdateMaintenanceRecordHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateMaintenanceRecordCommand, MaintenanceRecordDto>
{
    public async Task<Result<MaintenanceRecordDto>> Handle(UpdateMaintenanceRecordCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var startedOn = request.StartedOn.Date;
        var completedOn = request.CompletedOn?.Date;

        var validationError = MaintenanceData.ValidateDates(startedOn, completedOn, request.Notes);
        if (validationError is not null)
        {
            return Result<MaintenanceRecordDto>.Failure(validationError);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.MaintenanceRecords WHERE Id = @Id",
            new { Id = command.MaintenanceId },
            transaction,
            cancellationToken: ct));
        if (exists == 0)
        {
            return Result<MaintenanceRecordDto>.Failure(FleetData.NotFound("MAINTENANCE_NOT_FOUND", "سجل الصيانة غير موجود."));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE ops.MaintenanceRecords
            SET StartedOn = @StartedOn, CompletedOn = @CompletedOn, Notes = @Notes
            WHERE Id = @Id
            """,
            new
            {
                Id = command.MaintenanceId,
                StartedOn = startedOn,
                CompletedOn = completedOn,
                Notes = FleetData.NormalizeOptional(request.Notes)
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "MaintenanceRecord",
            command.MaintenanceId.ToString(CultureInfo.InvariantCulture),
            $"تعديل سجل صيانة رقم {command.MaintenanceId}",
            ct);

        var updated = await MaintenanceData.LoadAsync(connection, transaction, command.MaintenanceId, ct)
            ?? throw new InvalidOperationException("The updated maintenance record could not be reloaded.");

        return Result<MaintenanceRecordDto>.Success(updated);
    }
}
