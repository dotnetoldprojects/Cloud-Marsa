using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.AssetTypes;

public sealed record GetAssetTypesQuery(bool? IsActive = null, int? DepartmentId = null) : IQuery<IReadOnlyList<AssetTypeDto>>;

public sealed record CreateAssetTypeCommand(int ActorUserId, CreateAssetTypeRequest Request) : ICommand<AssetTypeDto>;

public sealed record UpdateAssetTypeCommand(int ActorUserId, int AssetTypeId, UpdateAssetTypeRequest Request) : ICommand<AssetTypeDto>;

internal sealed class AssetTypeRow
{
    public int Id { get; set; }

    public int DepartmentId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string NameAr { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    public int? DefaultCapacity { get; set; }

    public bool RequiresDriver { get; set; }

    public bool AllowsCompanions { get; set; }

    public bool IsActive { get; set; }
}

internal static class AssetTypeData
{
    private static readonly Regex CodeRegex = new(@"^[A-Z0-9_]{2,20}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static AssetTypeDto Map(AssetTypeRow row, DepartmentDto? department) =>
        new(
            row.Id,
            row.DepartmentId,
            department?.NameAr,
            row.Code,
            row.NameAr,
            row.NameEn,
            row.DefaultCapacity,
            row.RequiresDriver,
            row.AllowsCompanions,
            row.IsActive);

    public static Result<(string Code, string NameAr, string? NameEn, int? DefaultCapacity)> Validate(
        string? code,
        string? nameAr,
        string? nameEn,
        int? defaultCapacity)
    {
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodeRegex.IsMatch(normalizedCode))
        {
            return Result<(string, string, string?, int?)>.Failure(FleetData.Validation(
                "كود نوع الأصل لازم يكون من 2 إلى 20 حرفًا (A-Z أو أرقام أو _)."));
        }

        var normalizedNameAr = nameAr?.Trim() ?? string.Empty;
        if (normalizedNameAr.Length is 0 or > 80)
        {
            return Result<(string, string, string?, int?)>.Failure(FleetData.Validation(
                "اسم نوع الأصل بالعربي مطلوب (حتى 80 حرفًا)."));
        }

        var nameEnResult = FleetData.OptionalText(nameEn, 80, "الاسم بالإنجليزي");
        if (nameEnResult.Error is not null)
        {
            return Result<(string, string, string?, int?)>.Failure(nameEnResult.Error);
        }

        if (defaultCapacity is < 0 or > 1000)
        {
            return Result<(string, string, string?, int?)>.Failure(FleetData.Validation(
                "السعة الافتراضية لازم تكون بين 0 و1000."));
        }

        return Result<(string, string, string?, int?)>.Success(
            (normalizedCode, normalizedNameAr, nameEnResult.Value, defaultCapacity));
    }
}

internal sealed class GetAssetTypesHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetTypesQuery, IReadOnlyList<AssetTypeDto>>
{
    public async Task<Result<IReadOnlyList<AssetTypeDto>>> Handle(GetAssetTypesQuery query, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();
        if (query.IsActive is { } isActive)
        {
            conditions.Add("IsActive = @IsActive");
            parameters.Add("IsActive", isActive);
        }

        if (query.DepartmentId is { } departmentId)
        {
            conditions.Add("DepartmentId = @DepartmentId");
            parameters.Add("DepartmentId", departmentId);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<AssetTypeRow>(new CommandDefinition(
            "SELECT Id, DepartmentId, Code, NameAr, NameEn, DefaultCapacity, RequiresDriver, AllowsCompanions, IsActive FROM ops.AssetTypes" + whereSql + " ORDER BY Id",
            parameters,
            cancellationToken: ct))).AsList();

        var departments = await platformDirectory.GetDepartmentsAsync(
            rows.Select(row => row.DepartmentId).Distinct().ToArray(), ct);
        var items = rows.Select(row => AssetTypeData.Map(row, departments.GetValueOrDefault(row.DepartmentId))).ToList();

        return Result<IReadOnlyList<AssetTypeDto>>.Success(items);
    }
}

internal sealed class CreateAssetTypeHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<CreateAssetTypeCommand, AssetTypeDto>
{
    public async Task<Result<AssetTypeDto>> Handle(CreateAssetTypeCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = AssetTypeData.Validate(request.Code, request.NameAr, request.NameEn, request.DefaultCapacity);
        if (validation.IsFailure)
        {
            return Result<AssetTypeDto>.Failure(validation.Error);
        }

        var department = await platformDirectory.FindDepartmentAsync(request.DepartmentId, ct);
        if (department is null)
        {
            return Result<AssetTypeDto>.Failure(new Error(
                "DEPARTMENT_NOT_FOUND", "القسم المحدد غير موجود.", ErrorType.Validation));
        }

        var (code, nameAr, nameEn, defaultCapacity) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetTypes WHERE Code = @Code",
            new { Code = code },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<AssetTypeDto>.Failure(FleetData.Conflict(
                "ASSET_TYPE_CODE_TAKEN", $"كود نوع الأصل '{code}' مستخدم بالفعل."));
        }

        var requiresDriver = request.RequiresDriver ?? true;
        var allowsCompanions = request.AllowsCompanions ?? false;
        var isActive = request.IsActive ?? true;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.AssetTypes
                (DepartmentId, Code, NameAr, NameEn, DefaultCapacity, RequiresDriver, AllowsCompanions, IsActive)
            OUTPUT INSERTED.Id
            VALUES
                (@DepartmentId, @Code, @NameAr, @NameEn, @DefaultCapacity, @RequiresDriver, @AllowsCompanions, @IsActive)
            """,
            new
            {
                request.DepartmentId,
                Code = code,
                NameAr = nameAr,
                NameEn = nameEn,
                DefaultCapacity = defaultCapacity,
                RequiresDriver = requiresDriver,
                AllowsCompanions = allowsCompanions,
                IsActive = isActive
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "AssetType",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء نوع أصل: {code} - {nameAr}",
            ct);

        return Result<AssetTypeDto>.Success(new AssetTypeDto(
            id,
            request.DepartmentId,
            department.NameAr,
            code,
            nameAr,
            nameEn,
            defaultCapacity,
            requiresDriver,
            allowsCompanions,
            isActive));
    }
}

internal sealed class UpdateAssetTypeHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateAssetTypeCommand, AssetTypeDto>
{
    public async Task<Result<AssetTypeDto>> Handle(UpdateAssetTypeCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = AssetTypeData.Validate(request.Code, request.NameAr, request.NameEn, request.DefaultCapacity);
        if (validation.IsFailure)
        {
            return Result<AssetTypeDto>.Failure(validation.Error);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await connection.QuerySingleOrDefaultAsync<AssetTypeRow>(new CommandDefinition(
            "SELECT Id, DepartmentId, Code, NameAr, NameEn, DefaultCapacity, RequiresDriver, AllowsCompanions, IsActive FROM ops.AssetTypes WHERE Id = @Id",
            new { Id = command.AssetTypeId },
            transaction,
            cancellationToken: ct));
        if (current is null)
        {
            return Result<AssetTypeDto>.Failure(FleetData.NotFound("ASSET_TYPE_NOT_FOUND", "نوع الأصل غير موجود."));
        }

        var department = await platformDirectory.FindDepartmentAsync(request.DepartmentId, ct);
        if (department is null)
        {
            return Result<AssetTypeDto>.Failure(new Error(
                "DEPARTMENT_NOT_FOUND", "القسم المحدد غير موجود.", ErrorType.Validation));
        }

        var (code, nameAr, nameEn, defaultCapacity) = validation.Value;
        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetTypes WHERE Code = @Code AND Id <> @Id",
            new { Code = code, Id = command.AssetTypeId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<AssetTypeDto>.Failure(FleetData.Conflict(
                "ASSET_TYPE_CODE_TAKEN", $"كود نوع الأصل '{code}' مستخدم بالفعل."));
        }

        var requiresDriver = request.RequiresDriver ?? current.RequiresDriver;
        var allowsCompanions = request.AllowsCompanions ?? current.AllowsCompanions;
        var isActive = request.IsActive ?? current.IsActive;

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE ops.AssetTypes
            SET DepartmentId = @DepartmentId,
                Code = @Code,
                NameAr = @NameAr,
                NameEn = @NameEn,
                DefaultCapacity = @DefaultCapacity,
                RequiresDriver = @RequiresDriver,
                AllowsCompanions = @AllowsCompanions,
                IsActive = @IsActive
            WHERE Id = @Id
            """,
            new
            {
                Id = command.AssetTypeId,
                request.DepartmentId,
                Code = code,
                NameAr = nameAr,
                NameEn = nameEn,
                DefaultCapacity = defaultCapacity,
                RequiresDriver = requiresDriver,
                AllowsCompanions = allowsCompanions,
                IsActive = isActive
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "AssetType",
            command.AssetTypeId.ToString(CultureInfo.InvariantCulture),
            $"تعديل نوع أصل: {code} - {nameAr}",
            ct);

        return Result<AssetTypeDto>.Success(new AssetTypeDto(
            command.AssetTypeId,
            request.DepartmentId,
            department.NameAr,
            code,
            nameAr,
            nameEn,
            defaultCapacity,
            requiresDriver,
            allowsCompanions,
            isActive));
    }
}
