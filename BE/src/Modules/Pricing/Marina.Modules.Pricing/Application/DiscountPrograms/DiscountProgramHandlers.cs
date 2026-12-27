using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.DiscountPrograms;

public sealed record GetDiscountProgramsQuery(
    int? Page,
    int? PageSize,
    int? CustomerId,
    int? DepartmentId,
    bool? IsActive) : IQuery<DiscountProgramPageDto>;

public sealed record GetDiscountProgramByIdQuery(int Id) : IQuery<DiscountProgramDto>;

public sealed record CreateDiscountProgramCommand(int ActorUserId, CreateDiscountProgramRequest Request) : ICommand<DiscountProgramDto>;

public sealed record UpdateDiscountProgramCommand(int ActorUserId, int Id, UpdateDiscountProgramRequest Request) : ICommand<DiscountProgramDto>;

internal sealed class DiscountProgramRow
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public int? DepartmentId { get; set; }
    public byte Method { get; set; }
    public decimal Value { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public int? RequiredPermissionId { get; set; }
    public bool IsActive { get; set; }
}

internal static class DiscountProgramData
{
    public static DiscountProgramDto Map(DiscountProgramRow row) =>
        new(row.Id, row.NameAr, row.CustomerId, row.DepartmentId, row.Method, row.Value,
            row.ValidFrom, row.ValidTo, row.RequiredPermissionId, row.IsActive);

    public static async Task<DiscountProgramRow?> LoadRowAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<DiscountProgramRow>(new CommandDefinition(
            """
            SELECT Id, NameAr, CustomerId, DepartmentId, Method, Value, ValidFrom, ValidTo, RequiredPermissionId, IsActive
            FROM pricing.DiscountPrograms
            WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));

    public static async Task<Error?> ValidateAsync(
        IPlatformDirectory platformDirectory,
        ICrmDirectory crmDirectory,
        string? nameAr,
        int? customerId,
        int? departmentId,
        byte? method,
        decimal? value,
        DateTime validFrom,
        DateTime? validTo,
        CancellationToken ct)
    {
        var normalized = (nameAr ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 100)
            return PricingData.Validation("اسم برنامج الخصم مطلوب (حتى 100 حرف).");

        var m = method ?? 1;
        if (m is not (1 or 2))
            return PricingData.Validation("طريقة الخصم لازم تكون 1 (نسبة) أو 2 (مبلغ ثابت).");

        if (value is null or < 0 || (m == 1 && value > 100))
            return PricingData.Validation(m == 1 ? "نسبة الخصم لازم تكون بين 0 و 100." : "قيمة الخصم لا يمكن أن تكون سالبة.");

        if (PricingData.DateRange(validFrom, validTo, "تاريخ الانتهاء لا يسبق تاريخ البداية.") is { } dateErr)
            return dateErr;

        if (customerId is { } cId && await crmDirectory.FindCustomerAsync(cId, ct) is null)
            return PricingData.Validation("العميل غير موجود.");

        if (departmentId is { } dId && await platformDirectory.FindDepartmentAsync(dId, ct) is null)
            return PricingData.Validation("القسم غير موجود.");

        return null;
    }
}

internal sealed class GetDiscountProgramsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDiscountProgramsQuery, DiscountProgramPageDto>
{
    public async Task<Result<DiscountProgramPageDto>> Handle(GetDiscountProgramsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = PricingData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.CustomerId is { } customerId)
        {
            conditions.Add("CustomerId = @CustomerId");
            parameters.Add("CustomerId", customerId);
        }

        if (query.DepartmentId is { } departmentId)
        {
            conditions.Add("DepartmentId = @DepartmentId");
            parameters.Add("DepartmentId", departmentId);
        }

        if (query.IsActive is { } isActive)
        {
            conditions.Add("IsActive = @IsActive");
            parameters.Add("IsActive", isActive);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.DiscountPrograms" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<DiscountProgramRow>(new CommandDefinition(
            $"""
             SELECT Id, NameAr, CustomerId, DepartmentId, Method, Value, ValidFrom, ValidTo, RequiredPermissionId, IsActive
             FROM pricing.DiscountPrograms
             {whereSql}
             ORDER BY ValidFrom DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<DiscountProgramPageDto>.Success(
            new DiscountProgramPageDto(rows.Select(DiscountProgramData.Map).ToList(), page, pageSize, totalCount));
    }
}

internal sealed class GetDiscountProgramByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDiscountProgramByIdQuery, DiscountProgramDto>
{
    public async Task<Result<DiscountProgramDto>> Handle(GetDiscountProgramByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await DiscountProgramData.LoadRowAsync(connection, null, query.Id, ct);
        return row is null
            ? Result<DiscountProgramDto>.Failure(PricingData.NotFound("DISCOUNT_PROGRAM_NOT_FOUND", "برنامج الخصم غير موجود."))
            : Result<DiscountProgramDto>.Success(DiscountProgramData.Map(row));
    }
}

internal sealed class CreateDiscountProgramHandler(
    IUnitOfWork unitOfWork,
    IPlatformDirectory platformDirectory,
    ICrmDirectory crmDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateDiscountProgramCommand, DiscountProgramDto>
{
    public async Task<Result<DiscountProgramDto>> Handle(CreateDiscountProgramCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (await DiscountProgramData.ValidateAsync(
                platformDirectory, crmDirectory, req.NameAr, req.CustomerId, req.DepartmentId,
                req.Method, req.Value, req.ValidFrom, req.ValidTo, ct) is { } err)
            return Result<DiscountProgramDto>.Failure(err);

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;
        var nameAr = req.NameAr.Trim();

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO pricing.DiscountPrograms
                (NameAr, CustomerId, DepartmentId, Method, Value, ValidFrom, ValidTo, RequiredPermissionId, IsActive)
            OUTPUT INSERTED.Id
            VALUES
                (@NameAr, @CustomerId, @DepartmentId, @Method, @Value, @ValidFrom, @ValidTo, @RequiredPermissionId, @IsActive)
            """,
            new
            {
                NameAr = nameAr,
                req.CustomerId,
                req.DepartmentId,
                Method = req.Method ?? (byte)1,
                Value = MoneyMath.Round(req.Value!.Value),
                ValidFrom = req.ValidFrom.Date,
                ValidTo = req.ValidTo?.Date,
                req.RequiredPermissionId,
                IsActive = req.IsActive ?? true
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "DiscountProgram", id.ToString(),
            $"إضافة برنامج خصم: {nameAr}", ct);

        var created = await DiscountProgramData.LoadRowAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created discount program could not be reloaded.");
        return Result<DiscountProgramDto>.Success(DiscountProgramData.Map(created));
    }
}

internal sealed class UpdateDiscountProgramHandler(
    IUnitOfWork unitOfWork,
    IPlatformDirectory platformDirectory,
    ICrmDirectory crmDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateDiscountProgramCommand, DiscountProgramDto>
{
    public async Task<Result<DiscountProgramDto>> Handle(UpdateDiscountProgramCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await DiscountProgramData.LoadRowAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<DiscountProgramDto>.Failure(PricingData.NotFound("DISCOUNT_PROGRAM_NOT_FOUND", "برنامج الخصم غير موجود."));

        if (await DiscountProgramData.ValidateAsync(
                platformDirectory, crmDirectory, req.NameAr, req.CustomerId, req.DepartmentId,
                req.Method, req.Value, req.ValidFrom, req.ValidTo, ct) is { } err)
            return Result<DiscountProgramDto>.Failure(err);

        var nameAr = req.NameAr.Trim();

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE pricing.DiscountPrograms
            SET NameAr = @NameAr,
                CustomerId = @CustomerId,
                DepartmentId = @DepartmentId,
                Method = @Method,
                Value = @Value,
                ValidFrom = @ValidFrom,
                ValidTo = @ValidTo,
                RequiredPermissionId = @RequiredPermissionId,
                IsActive = @IsActive
            WHERE Id = @Id
            """,
            new
            {
                Id = command.Id,
                NameAr = nameAr,
                req.CustomerId,
                req.DepartmentId,
                Method = req.Method ?? existing.Method,
                Value = MoneyMath.Round(req.Value!.Value),
                ValidFrom = req.ValidFrom.Date,
                ValidTo = req.ValidTo?.Date,
                req.RequiredPermissionId,
                req.IsActive
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "DiscountProgram", command.Id.ToString(),
            $"تعديل برنامج خصم: {nameAr}", ct);

        var updated = await DiscountProgramData.LoadRowAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The updated discount program could not be reloaded.");
        return Result<DiscountProgramDto>.Success(DiscountProgramData.Map(updated));
    }
}
