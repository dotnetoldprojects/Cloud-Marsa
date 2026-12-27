using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.Drivers;

public sealed record GetDriverGuarantorsQuery(int DriverId) : IQuery<IReadOnlyList<DriverGuarantorDto>>;

public sealed record CreateDriverGuarantorCommand(int ActorUserId, int DriverId, CreateDriverGuarantorRequest Request)
    : ICommand<DriverGuarantorDto>;

public sealed record DeleteDriverGuarantorCommand(int ActorUserId, int DriverId, int GuarantorId) : ICommand<bool>;

internal sealed class DriverGuarantorRow
{
    public int Id { get; set; }

    public int DriverId { get; set; }

    public int GuarantorPartyId { get; set; }

    public string? Relationship { get; set; }
}

internal sealed class DriverPartyLookup
{
    public int Id { get; set; }

    public int PartyId { get; set; }
}

internal static class DriverGuarantorData
{
    public static DriverGuarantorDto Map(
        DriverGuarantorRow row,
        string driverNameAr,
        PartySummaryDto? guarantor) =>
        new(
            row.Id,
            row.DriverId,
            driverNameAr,
            row.GuarantorPartyId,
            guarantor?.FullNameAr ?? string.Empty,
            row.Relationship);

    public static async Task<DriverPartyLookup?> LoadDriverAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int driverId,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<DriverPartyLookup>(new CommandDefinition(
            "SELECT Id, PartyId FROM ops.Drivers WHERE Id = @Id",
            new { Id = driverId },
            transaction,
            cancellationToken: ct));
}

internal sealed class GetDriverGuarantorsHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetDriverGuarantorsQuery, IReadOnlyList<DriverGuarantorDto>>
{
    public async Task<Result<IReadOnlyList<DriverGuarantorDto>>> Handle(GetDriverGuarantorsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var driver = await DriverGuarantorData.LoadDriverAsync(connection, null, query.DriverId, ct);
        if (driver is null)
        {
            return Result<IReadOnlyList<DriverGuarantorDto>>.Failure(
                FleetData.NotFound("DRIVER_NOT_FOUND", "السائق غير موجود."));
        }

        var rows = (await connection.QueryAsync<DriverGuarantorRow>(new CommandDefinition(
            "SELECT Id, DriverId, GuarantorPartyId, Relationship FROM ops.DriverGuarantors WHERE DriverId = @DriverId ORDER BY Id",
            new { query.DriverId },
            cancellationToken: ct))).AsList();

        var driverParty = await platformDirectory.FindPartyAsync(driver.PartyId, ct);
        var guarantors = await platformDirectory.GetPartiesAsync(
            rows.Select(row => row.GuarantorPartyId).Distinct().ToArray(), ct);
        var driverName = driverParty?.FullNameAr ?? string.Empty;

        var items = rows
            .Select(row => DriverGuarantorData.Map(row, driverName, guarantors.GetValueOrDefault(row.GuarantorPartyId)))
            .ToList();

        return Result<IReadOnlyList<DriverGuarantorDto>>.Success(items);
    }
}

internal sealed class CreateDriverGuarantorHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<CreateDriverGuarantorCommand, DriverGuarantorDto>
{
    public async Task<Result<DriverGuarantorDto>> Handle(CreateDriverGuarantorCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var relationshipResult = FleetData.OptionalText(request.Relationship, 50, "صلة القرابة");
        if (relationshipResult.Error is not null)
        {
            return Result<DriverGuarantorDto>.Failure(relationshipResult.Error);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var driver = await DriverGuarantorData.LoadDriverAsync(connection, transaction, command.DriverId, ct);
        if (driver is null)
        {
            return Result<DriverGuarantorDto>.Failure(FleetData.NotFound("DRIVER_NOT_FOUND", "السائق غير موجود."));
        }

        var guarantor = await platformDirectory.FindPartyAsync(request.GuarantorPartyId, ct);
        if (guarantor is null)
        {
            return Result<DriverGuarantorDto>.Failure(new Error("PARTY_NOT_FOUND", "الشخص المحدد غير موجود.", ErrorType.Validation));
        }

        if (request.GuarantorPartyId == driver.PartyId)
        {
            return Result<DriverGuarantorDto>.Failure(new Error(
                "GUARANTOR_IS_DRIVER", "لا يمكن أن يكون السائق ضامنًا لنفسه.", ErrorType.Validation));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.DriverGuarantors WHERE DriverId = @DriverId AND GuarantorPartyId = @GuarantorPartyId",
            new { command.DriverId, request.GuarantorPartyId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DriverGuarantorDto>.Failure(FleetData.Conflict(
                "GUARANTOR_TAKEN", "الشخص مسجل كضامن لهذا السائق بالفعل."));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.DriverGuarantors (DriverId, GuarantorPartyId, Relationship)
            OUTPUT INSERTED.Id
            VALUES (@DriverId, @GuarantorPartyId, @Relationship)
            """,
            new { command.DriverId, request.GuarantorPartyId, Relationship = relationshipResult.Value },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "DriverGuarantor",
            id.ToString(CultureInfo.InvariantCulture),
            $"إضافة ضامن للسائق رقم {command.DriverId}: {guarantor.FullNameAr}",
            ct);

        var driverParty = await platformDirectory.FindPartyAsync(driver.PartyId, ct);
        var dto = new DriverGuarantorDto(
            id,
            command.DriverId,
            driverParty?.FullNameAr ?? string.Empty,
            request.GuarantorPartyId,
            guarantor.FullNameAr,
            relationshipResult.Value);

        return Result<DriverGuarantorDto>.Success(dto);
    }
}

internal sealed class DeleteDriverGuarantorHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<DeleteDriverGuarantorCommand, bool>
{
    public async Task<Result<bool>> Handle(DeleteDriverGuarantorCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var driverExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Drivers WHERE Id = @Id",
            new { Id = command.DriverId },
            transaction,
            cancellationToken: ct));
        if (driverExists == 0)
        {
            return Result<bool>.Failure(FleetData.NotFound("DRIVER_NOT_FOUND", "السائق غير موجود."));
        }

        var affected = await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM ops.DriverGuarantors WHERE Id = @Id AND DriverId = @DriverId",
            new { Id = command.GuarantorId, command.DriverId },
            transaction,
            cancellationToken: ct));
        if (affected == 0)
        {
            return Result<bool>.Failure(FleetData.NotFound("GUARANTOR_NOT_FOUND", "الضامن غير موجود."));
        }

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Delete,
            "DriverGuarantor",
            command.GuarantorId.ToString(CultureInfo.InvariantCulture),
            $"حذف ضامن رقم {command.GuarantorId} عن السائق رقم {command.DriverId}",
            ct);

        return Result<bool>.Success(true);
    }
}
