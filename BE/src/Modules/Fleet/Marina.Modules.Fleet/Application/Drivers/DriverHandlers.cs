using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Hr.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.Drivers;

public sealed record GetDriversQuery(
    int? Page = 1,
    int? PageSize = 20,
    string? Search = null,
    int? DriverTypeId = null,
    bool? IsActive = null) : IQuery<DriverPageDto>;

public sealed record GetDriverByIdQuery(int Id) : IQuery<DriverDto>;

public sealed record CreateDriverCommand(int ActorUserId, CreateDriverRequest Request) : ICommand<DriverDto>;

public sealed record UpdateDriverCommand(int ActorUserId, int DriverId, UpdateDriverRequest Request) : ICommand<DriverDto>;

internal sealed class DriverRow
{
    public int Id { get; set; }

    public int PartyId { get; set; }

    public int DriverTypeId { get; set; }

    public string DriverTypeNameAr { get; set; } = string.Empty;

    public int? EmployeeId { get; set; }

    public string? LicenseNo { get; set; }

    public DateTime? LicenseExpiry { get; set; }

    public decimal CommissionPercent { get; set; }

    public bool IsActive { get; set; }
}

internal static class DriverData
{
    public const string SelectSql = """
        SELECT d.Id, d.PartyId, d.DriverTypeId, t.NameAr AS DriverTypeNameAr, d.EmployeeId,
               d.LicenseNo, d.LicenseExpiry, d.CommissionPercent, d.IsActive
        FROM ops.Drivers d
        INNER JOIN ops.DriverTypes t ON t.Id = d.DriverTypeId
        """;

    public static DriverDto Map(DriverRow row, PartySummaryDto? party) =>
        new(
            row.Id,
            row.PartyId,
            party?.FullNameAr ?? string.Empty,
            party?.Mobile,
            party?.Email,
            party?.NationalId,
            party?.IsActive ?? false,
            row.DriverTypeId,
            row.DriverTypeNameAr,
            row.EmployeeId,
            row.LicenseNo,
            row.LicenseExpiry,
            row.CommissionPercent,
            row.IsActive);

    public static async Task<DriverRow?> LoadRowAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int driverId,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<DriverRow>(new CommandDefinition(
            SelectSql + " WHERE d.Id = @Id",
            new { Id = driverId },
            transaction,
            cancellationToken: ct));

    public static async Task<DriverDto> LoadDtoAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int driverId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var row = await LoadRowAsync(connection, transaction, driverId, ct)
            ?? throw new InvalidOperationException("The driver could not be reloaded.");
        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Map(row, party);
    }

    public static Result<(decimal CommissionPercent, string? LicenseNo)> Validate(
        decimal? commissionPercent,
        string? licenseNo,
        DateTime? licenseExpiry)
    {
        var commission = decimal.Round(commissionPercent ?? 0m, 2, MidpointRounding.AwayFromZero);
        if (commission is < 0 or > 100)
        {
            return Result<(decimal, string?)>.Failure(
                FleetData.Validation("نسبة عمولة السائق لازم تكون بين 0 و100."));
        }

        var license = FleetData.OptionalText(licenseNo, 50, "رقم الرخصة");
        if (license.Error is not null)
        {
            return Result<(decimal, string?)>.Failure(license.Error);
        }

        if (!FleetData.IsPlausibleDate(licenseExpiry))
        {
            return Result<(decimal, string?)>.Failure(
                FleetData.Validation("تاريخ انتهاء الرخصة لازم يكون بين سنة 1900 وسنة 2200."));
        }

        return Result<(decimal, string?)>.Success((commission, license.Value));
    }
}

internal sealed class GetDriversHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetDriversQuery, DriverPageDto>
{
    public async Task<Result<DriverPageDto>> Handle(GetDriversQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FleetData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var partyIds = await platformDirectory.SearchPartyIdsAsync(query.Search, ct);
            if (partyIds.Count == 0)
            {
                return Result<DriverPageDto>.Success(new DriverPageDto([], page, pageSize, 0));
            }

            conditions.Add("d.PartyId IN @PartyIds");
            parameters.Add("PartyIds", partyIds.ToArray());
        }

        if (query.DriverTypeId is { } driverTypeId)
        {
            conditions.Add("d.DriverTypeId = @DriverTypeId");
            parameters.Add("DriverTypeId", driverTypeId);
        }

        if (query.IsActive is { } isActive)
        {
            conditions.Add("d.IsActive = @IsActive");
            parameters.Add("IsActive", isActive);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Drivers d" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<DriverRow>(new CommandDefinition(
            $"""
             {DriverData.SelectSql}
             {whereSql}
             ORDER BY d.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var parties = await platformDirectory.GetPartiesAsync(rows.Select(row => row.PartyId).ToArray(), ct);
        var items = rows.Select(row => DriverData.Map(row, parties.GetValueOrDefault(row.PartyId))).ToList();

        return Result<DriverPageDto>.Success(new DriverPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetDriverByIdHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetDriverByIdQuery, DriverDto>
{
    public async Task<Result<DriverDto>> Handle(GetDriverByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await DriverData.LoadRowAsync(connection, null, query.Id, ct);
        if (row is null)
        {
            return Result<DriverDto>.Failure(FleetData.NotFound("DRIVER_NOT_FOUND", "السائق غير موجود."));
        }

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Result<DriverDto>.Success(DriverData.Map(row, party));
    }
}

internal sealed class CreateDriverHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory,
    IHrDirectory hrDirectory)
    : ICommandHandler<CreateDriverCommand, DriverDto>
{
    public async Task<Result<DriverDto>> Handle(CreateDriverCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = DriverData.Validate(request.CommissionPercent, request.LicenseNo, request.LicenseExpiry);
        if (validation.IsFailure)
        {
            return Result<DriverDto>.Failure(validation.Error);
        }

        var (commission, licenseNo) = validation.Value;

        var party = await platformDirectory.FindPartyAsync(request.PartyId, ct);
        if (party is null)
        {
            return Result<DriverDto>.Failure(new Error("PARTY_NOT_FOUND", "الشخص المحدد غير موجود.", ErrorType.Validation));
        }

        if (request.EmployeeId is { } employeeId)
        {
            var employee = await hrDirectory.FindEmployeeAsync(employeeId, ct);
            if (employee is null)
            {
                return Result<DriverDto>.Failure(new Error("EMPLOYEE_NOT_FOUND", "الموظف المحدد غير موجود.", ErrorType.Validation));
            }

            if (employee.PartyId != request.PartyId)
            {
                return Result<DriverDto>.Failure(new Error(
                    "DRIVER_EMPLOYEE_MISMATCH", "الموظف المحدد لا يخص نفس شخص السائق.", ErrorType.Validation));
            }
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var typeExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.DriverTypes WHERE Id = @Id",
            new { Id = request.DriverTypeId },
            transaction,
            cancellationToken: ct));
        if (typeExists == 0)
        {
            return Result<DriverDto>.Failure(new Error("DRIVER_TYPE_NOT_FOUND", "نوع السائق المحدد غير موجود.", ErrorType.Validation));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Drivers WHERE PartyId = @PartyId",
            new { request.PartyId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DriverDto>.Failure(FleetData.Conflict("DRIVER_PARTY_TAKEN", "الشخص مسجل كسائق بالفعل."));
        }

        var isActive = request.IsActive ?? true;
        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.Drivers
                (PartyId, DriverTypeId, EmployeeId, LicenseNo, LicenseExpiry, CommissionPercent, IsActive)
            OUTPUT INSERTED.Id
            VALUES
                (@PartyId, @DriverTypeId, @EmployeeId, @LicenseNo, @LicenseExpiry, @CommissionPercent, @IsActive)
            """,
            new
            {
                request.PartyId,
                request.DriverTypeId,
                request.EmployeeId,
                LicenseNo = licenseNo,
                LicenseExpiry = request.LicenseExpiry?.Date,
                CommissionPercent = commission,
                IsActive = isActive
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Driver",
            id.ToString(CultureInfo.InvariantCulture),
            $"إضافة سائق: {party.FullNameAr}",
            ct);

        var created = await DriverData.LoadDtoAsync(connection, transaction, id, platformDirectory, ct);
        return Result<DriverDto>.Success(created);
    }
}

internal sealed class UpdateDriverHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory,
    IHrDirectory hrDirectory)
    : ICommandHandler<UpdateDriverCommand, DriverDto>
{
    public async Task<Result<DriverDto>> Handle(UpdateDriverCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = DriverData.Validate(request.CommissionPercent, request.LicenseNo, request.LicenseExpiry);
        if (validation.IsFailure)
        {
            return Result<DriverDto>.Failure(validation.Error);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await DriverData.LoadRowAsync(connection, transaction, command.DriverId, ct);
        if (current is null)
        {
            return Result<DriverDto>.Failure(FleetData.NotFound("DRIVER_NOT_FOUND", "السائق غير موجود."));
        }

        if (request.EmployeeId is { } employeeId)
        {
            var employee = await hrDirectory.FindEmployeeAsync(employeeId, ct);
            if (employee is null)
            {
                return Result<DriverDto>.Failure(new Error("EMPLOYEE_NOT_FOUND", "الموظف المحدد غير موجود.", ErrorType.Validation));
            }

            if (employee.PartyId != current.PartyId)
            {
                return Result<DriverDto>.Failure(new Error(
                    "DRIVER_EMPLOYEE_MISMATCH", "الموظف المحدد لا يخص نفس شخص السائق.", ErrorType.Validation));
            }
        }

        var typeExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.DriverTypes WHERE Id = @Id",
            new { Id = request.DriverTypeId },
            transaction,
            cancellationToken: ct));
        if (typeExists == 0)
        {
            return Result<DriverDto>.Failure(new Error("DRIVER_TYPE_NOT_FOUND", "نوع السائق المحدد غير موجود.", ErrorType.Validation));
        }

        var (commission, licenseNo) = validation.Value;
        var isActive = request.IsActive ?? current.IsActive;

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE ops.Drivers
            SET DriverTypeId = @DriverTypeId,
                EmployeeId = @EmployeeId,
                LicenseNo = @LicenseNo,
                LicenseExpiry = @LicenseExpiry,
                CommissionPercent = @CommissionPercent,
                IsActive = @IsActive
            WHERE Id = @Id
            """,
            new
            {
                Id = command.DriverId,
                request.DriverTypeId,
                request.EmployeeId,
                LicenseNo = licenseNo,
                LicenseExpiry = request.LicenseExpiry?.Date,
                CommissionPercent = commission,
                IsActive = isActive
            },
            transaction,
            cancellationToken: ct));

        var party = await platformDirectory.FindPartyAsync(current.PartyId, ct);

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Driver",
            command.DriverId.ToString(CultureInfo.InvariantCulture),
            $"تعديل سائق: {party?.FullNameAr ?? current.PartyId.ToString(CultureInfo.InvariantCulture)}",
            ct);

        var updated = await DriverData.LoadDtoAsync(connection, transaction, command.DriverId, platformDirectory, ct);
        return Result<DriverDto>.Success(updated);
    }
}
