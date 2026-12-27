using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.Assets;

public sealed record GetAssetsQuery(
    int? Page = 1,
    int? PageSize = 20,
    string? Search = null,
    int? AssetTypeId = null,
    byte? Status = null,
    bool? IsOperated = null,
    int? DepartmentId = null) : IQuery<AssetPageDto>;

public sealed record GetAssetByIdQuery(int Id) : IQuery<AssetDto>;

public sealed record CreateAssetCommand(int ActorUserId, CreateAssetRequest Request) : ICommand<AssetDto>;

public sealed record UpdateAssetCommand(int ActorUserId, int AssetId, UpdateAssetRequest Request) : ICommand<AssetDto>;

internal sealed class AssetRow
{
    public int Id { get; set; }

    public int AssetTypeId { get; set; }

    public string AssetTypeCode { get; set; } = string.Empty;

    public string AssetTypeNameAr { get; set; } = string.Empty;

    public int DepartmentId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? RegistrationNo { get; set; }

    public string? ReferenceNo { get; set; }

    public decimal? LengthM { get; set; }

    public decimal? WidthM { get; set; }

    public decimal? HeightM { get; set; }

    public int? Capacity { get; set; }

    public string? EngineType { get; set; }

    public string? EngineNumber { get; set; }

    public decimal? FuelPerHour { get; set; }

    public DateTime? LicenseIssuedOn { get; set; }

    public DateTime? LicenseExpiresOn { get; set; }

    public TimeSpan? OperatingFrom { get; set; }

    public TimeSpan? OperatingTo { get; set; }

    public int DisplayOrder { get; set; }

    public byte Status { get; set; }

    public bool IsOperated { get; set; }

    public DateTime CreatedAt { get; set; }
}

internal sealed record AssetValues(
    int AssetTypeId,
    string Name,
    string? RegistrationNo,
    string? ReferenceNo,
    decimal? LengthM,
    decimal? WidthM,
    decimal? HeightM,
    int? Capacity,
    string? EngineType,
    string? EngineNumber,
    decimal? FuelPerHour,
    DateTime? LicenseIssuedOn,
    DateTime? LicenseExpiresOn,
    TimeSpan? OperatingFrom,
    TimeSpan? OperatingTo,
    int DisplayOrder,
    byte Status,
    bool IsOperated);

internal static class AssetData
{
    internal const string SelectSql = """
        SELECT a.Id, a.AssetTypeId, t.Code AS AssetTypeCode, t.NameAr AS AssetTypeNameAr, t.DepartmentId,
               a.Name, a.RegistrationNo, a.ReferenceNo, a.LengthM, a.WidthM, a.HeightM, a.Capacity,
               a.EngineType, a.EngineNumber, a.FuelPerHour, a.LicenseIssuedOn, a.LicenseExpiresOn,
               a.OperatingFrom, a.OperatingTo, a.DisplayOrder, a.Status, a.IsOperated, a.CreatedAt
        FROM ops.Assets a
        INNER JOIN ops.AssetTypes t ON t.Id = a.AssetTypeId
        """;

    public static AssetDto Map(AssetRow row, DepartmentDto? department) =>
        new(
            row.Id,
            row.AssetTypeId,
            row.AssetTypeCode,
            row.AssetTypeNameAr,
            row.DepartmentId,
            department?.NameAr,
            row.Name,
            row.RegistrationNo,
            row.ReferenceNo,
            row.LengthM,
            row.WidthM,
            row.HeightM,
            row.Capacity,
            row.EngineType,
            row.EngineNumber,
            row.FuelPerHour,
            row.LicenseIssuedOn,
            row.LicenseExpiresOn,
            row.OperatingFrom,
            row.OperatingTo,
            row.DisplayOrder,
            row.Status,
            row.IsOperated,
            row.CreatedAt);

    public static async Task<AssetDto?> LoadAssetAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int assetId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<AssetRow>(new CommandDefinition(
            SelectSql + " WHERE a.Id = @Id",
            new { Id = assetId },
            transaction,
            cancellationToken: ct));
        if (row is null)
        {
            return null;
        }

        var department = await platformDirectory.FindDepartmentAsync(row.DepartmentId, ct);
        return Map(row, department);
    }

    public static Result<AssetValues> Validate(
        int assetTypeId,
        string? name,
        string? registrationNo,
        string? referenceNo,
        decimal? lengthM,
        decimal? widthM,
        decimal? heightM,
        int? capacity,
        string? engineType,
        string? engineNumber,
        decimal? fuelPerHour,
        DateTime? licenseIssuedOn,
        DateTime? licenseExpiresOn,
        TimeSpan? operatingFrom,
        TimeSpan? operatingTo,
        int? displayOrder,
        byte? status,
        bool? isOperated,
        int existingDisplayOrder,
        byte existingStatus,
        bool existingIsOperated)
    {
        var normalizedName = name?.Trim() ?? string.Empty;
        if (normalizedName.Length is 0 or > 80)
        {
            return Result<AssetValues>.Failure(FleetData.Validation("اسم الأصل مطلوب (حتى 80 حرفًا)."));
        }

        var registration = FleetData.OptionalText(registrationNo, 50, "رقم التسجيل");
        if (registration.Error is not null)
        {
            return Result<AssetValues>.Failure(registration.Error);
        }

        var reference = FleetData.OptionalText(referenceNo, 50, "الرقم المرجعي");
        if (reference.Error is not null)
        {
            return Result<AssetValues>.Failure(reference.Error);
        }

        var engine = FleetData.OptionalText(engineType, 50, "نوع المحرك");
        if (engine.Error is not null)
        {
            return Result<AssetValues>.Failure(engine.Error);
        }

        var engineNo = FleetData.OptionalText(engineNumber, 50, "رقم المحرك");
        if (engineNo.Error is not null)
        {
            return Result<AssetValues>.Failure(engineNo.Error);
        }

        if (lengthM is < 0 or > 999_999.99m || widthM is < 0 or > 999_999.99m ||
            heightM is < 0 or > 999_999.99m || fuelPerHour is < 0 or > 999_999.99m)
        {
            return Result<AssetValues>.Failure(FleetData.Validation(
                "الأبعاد أو استهلاك الوقود لازم تكون بين 0 و999,999.99."));
        }

        if (capacity is < 0 or > 32767)
        {
            return Result<AssetValues>.Failure(FleetData.Validation("السعة لازم تكون بين 0 و32767."));
        }

        var dateError = FleetData.DateRange(licenseIssuedOn, licenseExpiresOn, "تاريخ انتهاء الترخيص لا يسبق تاريخ الإصدار.");
        if (dateError is not null)
        {
            return Result<AssetValues>.Failure(dateError);
        }

        if (operatingFrom is { } from && (from < TimeSpan.Zero || from >= TimeSpan.FromDays(1)))
        {
            return Result<AssetValues>.Failure(FleetData.Validation("وقت بداية التشغيل غير صحيح."));
        }

        if (operatingTo is { } to && (to < TimeSpan.Zero || to >= TimeSpan.FromDays(1)))
        {
            return Result<AssetValues>.Failure(FleetData.Validation("وقت نهاية التشغيل غير صحيح."));
        }

        if (displayOrder is < 0)
        {
            return Result<AssetValues>.Failure(FleetData.Validation("ترتيب العرض لازم يكون 0 أو أكثر."));
        }

        var resolvedStatus = status ?? existingStatus;
        if (resolvedStatus is < 1 or > 3)
        {
            return Result<AssetValues>.Failure(FleetData.Validation("حالة الأصل لازم تكون 1 أو 2 أو 3."));
        }

        return Result<AssetValues>.Success(new AssetValues(
            assetTypeId,
            normalizedName,
            registration.Value,
            reference.Value,
            Round(lengthM),
            Round(widthM),
            Round(heightM),
            capacity,
            engine.Value,
            engineNo.Value,
            Round(fuelPerHour),
            licenseIssuedOn?.Date,
            licenseExpiresOn?.Date,
            operatingFrom,
            operatingTo,
            displayOrder ?? existingDisplayOrder,
            resolvedStatus,
            isOperated ?? existingIsOperated));
    }

    private static decimal? Round(decimal? value) =>
        value is null ? null : decimal.Round(value.Value, 2, MidpointRounding.AwayFromZero);
}

internal sealed class GetAssetsHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetsQuery, AssetPageDto>
{
    public async Task<Result<AssetPageDto>> Handle(GetAssetsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FleetData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            conditions.Add("(a.Name LIKE @Search ESCAPE '\\' OR a.RegistrationNo LIKE @Search ESCAPE '\\' OR a.ReferenceNo LIKE @Search ESCAPE '\\')");
            parameters.Add("Search", "%" + FleetData.EscapeLike(query.Search.Trim()) + "%");
        }

        if (query.AssetTypeId is { } assetTypeId)
        {
            conditions.Add("a.AssetTypeId = @AssetTypeId");
            parameters.Add("AssetTypeId", assetTypeId);
        }

        if (query.DepartmentId is { } departmentId)
        {
            conditions.Add("t.DepartmentId = @DepartmentId");
            parameters.Add("DepartmentId", departmentId);
        }

        if (query.Status is { } status)
        {
            conditions.Add("a.Status = @Status");
            parameters.Add("Status", status);
        }

        if (query.IsOperated is { } isOperated)
        {
            conditions.Add("a.IsOperated = @IsOperated");
            parameters.Add("IsOperated", isOperated);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Assets a INNER JOIN ops.AssetTypes t ON t.Id = a.AssetTypeId" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<AssetRow>(new CommandDefinition(
            $"""
             {AssetData.SelectSql}
             {whereSql}
             ORDER BY a.DisplayOrder, a.Id
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var departments = await platformDirectory.GetDepartmentsAsync(
            rows.Select(row => row.DepartmentId).Distinct().ToArray(), ct);
        var items = rows
            .Select(row => AssetData.Map(row, departments.GetValueOrDefault(row.DepartmentId)))
            .ToList();

        return Result<AssetPageDto>.Success(new AssetPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetAssetByIdHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetByIdQuery, AssetDto>
{
    public async Task<Result<AssetDto>> Handle(GetAssetByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var asset = await AssetData.LoadAssetAsync(connection, null, query.Id, platformDirectory, ct);

        return asset is null
            ? Result<AssetDto>.Failure(FleetData.NotFound("ASSET_NOT_FOUND", "الأصل غير موجود."))
            : Result<AssetDto>.Success(asset);
    }
}

internal sealed class CreateAssetHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory,
    IClock clock)
    : ICommandHandler<CreateAssetCommand, AssetDto>
{
    public async Task<Result<AssetDto>> Handle(CreateAssetCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = AssetData.Validate(
            request.AssetTypeId,
            request.Name,
            request.RegistrationNo,
            request.ReferenceNo,
            request.LengthM,
            request.WidthM,
            request.HeightM,
            request.Capacity,
            request.EngineType,
            request.EngineNumber,
            request.FuelPerHour,
            request.LicenseIssuedOn,
            request.LicenseExpiresOn,
            request.OperatingFrom,
            request.OperatingTo,
            request.DisplayOrder,
            request.Status,
            request.IsOperated,
            0,
            1,
            true);
        if (validation.IsFailure)
        {
            return Result<AssetDto>.Failure(validation.Error);
        }

        var values = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var assetTypeExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetTypes WHERE Id = @Id",
            new { Id = values.AssetTypeId },
            transaction,
            cancellationToken: ct));
        if (assetTypeExists == 0)
        {
            return Result<AssetDto>.Failure(new Error("ASSET_TYPE_NOT_FOUND", "نوع الأصل المحدد غير موجود.", ErrorType.Validation));
        }

        if (values.RegistrationNo is not null)
        {
            var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM ops.Assets WHERE RegistrationNo = @RegistrationNo",
                new { values.RegistrationNo },
                transaction,
                cancellationToken: ct));
            if (taken > 0)
            {
                return Result<AssetDto>.Failure(FleetData.Conflict(
                    "ASSET_REGISTRATION_TAKEN", "رقم التسجيل مستخدم لأصل آخر بالفعل."));
            }
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.Assets
                (AssetTypeId, Name, RegistrationNo, ReferenceNo, LengthM, WidthM, HeightM, Capacity,
                 EngineType, EngineNumber, FuelPerHour, LicenseIssuedOn, LicenseExpiresOn,
                 OperatingFrom, OperatingTo, DisplayOrder, Status, IsOperated, CreatedAt, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@AssetTypeId, @Name, @RegistrationNo, @ReferenceNo, @LengthM, @WidthM, @HeightM, @Capacity,
                 @EngineType, @EngineNumber, @FuelPerHour, @LicenseIssuedOn, @LicenseExpiresOn,
                 @OperatingFrom, @OperatingTo, @DisplayOrder, @Status, @IsOperated, @CreatedAt, @CreatedBy)
            """,
            new
            {
                values.AssetTypeId,
                values.Name,
                values.RegistrationNo,
                values.ReferenceNo,
                values.LengthM,
                values.WidthM,
                values.HeightM,
                values.Capacity,
                values.EngineType,
                values.EngineNumber,
                values.FuelPerHour,
                values.LicenseIssuedOn,
                values.LicenseExpiresOn,
                values.OperatingFrom,
                values.OperatingTo,
                values.DisplayOrder,
                values.Status,
                values.IsOperated,
                CreatedAt = clock.UtcNow,
                CreatedBy = command.ActorUserId
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Asset",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء أصل: {values.Name}",
            ct);

        var created = await AssetData.LoadAssetAsync(connection, transaction, id, platformDirectory, ct)
            ?? throw new InvalidOperationException("The created asset could not be reloaded.");

        return Result<AssetDto>.Success(created);
    }
}

internal sealed class UpdateAssetHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateAssetCommand, AssetDto>
{
    public async Task<Result<AssetDto>> Handle(UpdateAssetCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await connection.QuerySingleOrDefaultAsync<AssetRow>(new CommandDefinition(
            """
            SELECT a.Id, a.AssetTypeId, t.Code AS AssetTypeCode, t.NameAr AS AssetTypeNameAr, t.DepartmentId,
                   a.Name, a.RegistrationNo, a.ReferenceNo, a.LengthM, a.WidthM, a.HeightM, a.Capacity,
                   a.EngineType, a.EngineNumber, a.FuelPerHour, a.LicenseIssuedOn, a.LicenseExpiresOn,
                   a.OperatingFrom, a.OperatingTo, a.DisplayOrder, a.Status, a.IsOperated, a.CreatedAt
            FROM ops.Assets a
            INNER JOIN ops.AssetTypes t ON t.Id = a.AssetTypeId
            WHERE a.Id = @Id
            """,
            new { Id = command.AssetId },
            transaction,
            cancellationToken: ct));
        if (current is null)
        {
            return Result<AssetDto>.Failure(FleetData.NotFound("ASSET_NOT_FOUND", "الأصل غير موجود."));
        }

        var validation = AssetData.Validate(
            request.AssetTypeId,
            request.Name,
            request.RegistrationNo,
            request.ReferenceNo,
            request.LengthM,
            request.WidthM,
            request.HeightM,
            request.Capacity,
            request.EngineType,
            request.EngineNumber,
            request.FuelPerHour,
            request.LicenseIssuedOn,
            request.LicenseExpiresOn,
            request.OperatingFrom,
            request.OperatingTo,
            request.DisplayOrder,
            request.Status,
            request.IsOperated,
            current.DisplayOrder,
            current.Status,
            current.IsOperated);
        if (validation.IsFailure)
        {
            return Result<AssetDto>.Failure(validation.Error);
        }

        var values = validation.Value;
        var assetTypeExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetTypes WHERE Id = @Id",
            new { Id = values.AssetTypeId },
            transaction,
            cancellationToken: ct));
        if (assetTypeExists == 0)
        {
            return Result<AssetDto>.Failure(new Error("ASSET_TYPE_NOT_FOUND", "نوع الأصل المحدد غير موجود.", ErrorType.Validation));
        }

        if (values.RegistrationNo is not null)
        {
            var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM ops.Assets WHERE RegistrationNo = @RegistrationNo AND Id <> @Id",
                new { values.RegistrationNo, Id = command.AssetId },
                transaction,
                cancellationToken: ct));
            if (taken > 0)
            {
                return Result<AssetDto>.Failure(FleetData.Conflict(
                    "ASSET_REGISTRATION_TAKEN", "رقم التسجيل مستخدم لأصل آخر بالفعل."));
            }
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE ops.Assets
            SET AssetTypeId = @AssetTypeId,
                Name = @Name,
                RegistrationNo = @RegistrationNo,
                ReferenceNo = @ReferenceNo,
                LengthM = @LengthM,
                WidthM = @WidthM,
                HeightM = @HeightM,
                Capacity = @Capacity,
                EngineType = @EngineType,
                EngineNumber = @EngineNumber,
                FuelPerHour = @FuelPerHour,
                LicenseIssuedOn = @LicenseIssuedOn,
                LicenseExpiresOn = @LicenseExpiresOn,
                OperatingFrom = @OperatingFrom,
                OperatingTo = @OperatingTo,
                DisplayOrder = @DisplayOrder,
                Status = @Status,
                IsOperated = @IsOperated
            WHERE Id = @Id
            """,
            new
            {
                Id = command.AssetId,
                values.AssetTypeId,
                values.Name,
                values.RegistrationNo,
                values.ReferenceNo,
                values.LengthM,
                values.WidthM,
                values.HeightM,
                values.Capacity,
                values.EngineType,
                values.EngineNumber,
                values.FuelPerHour,
                values.LicenseIssuedOn,
                values.LicenseExpiresOn,
                values.OperatingFrom,
                values.OperatingTo,
                values.DisplayOrder,
                values.Status,
                values.IsOperated
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Asset",
            command.AssetId.ToString(CultureInfo.InvariantCulture),
            $"تعديل أصل: {values.Name}",
            ct);

        var updated = await AssetData.LoadAssetAsync(connection, transaction, command.AssetId, platformDirectory, ct)
            ?? throw new InvalidOperationException("The updated asset could not be reloaded.");

        return Result<AssetDto>.Success(updated);
    }
}
