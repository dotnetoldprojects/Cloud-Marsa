using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.ServiceItems;

public sealed record GetServiceItemsQuery(
    int? Page,
    int? PageSize,
    int? CategoryId,
    int? DepartmentId,
    byte? ItemKind,
    bool? IsActive) : IQuery<ServiceItemPageDto>;

public sealed record GetServiceItemByIdQuery(int Id) : IQuery<ServiceItemDto>;

public sealed record CreateServiceItemCommand(int ActorUserId, CreateServiceItemRequest Request) : ICommand<ServiceItemDto>;

public sealed record UpdateServiceItemCommand(int ActorUserId, int ServiceItemId, UpdateServiceItemRequest Request) : ICommand<ServiceItemDto>;

internal sealed class ServiceItemRow
{
    public int Id { get; set; }
    public int? CategoryId { get; set; }
    public int? DepartmentId { get; set; }
    public byte ItemKind { get; set; }
    public bool CountsTowardCapacity { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public int? TaxRateId { get; set; }
    public bool IsActive { get; set; }
}

internal sealed class ServiceItemData
{
    public static ServiceItemDto Map(ServiceItemRow row) =>
        new(row.Id, row.CategoryId, row.DepartmentId, row.ItemKind, row.CountsTowardCapacity, row.NameAr, row.NameEn, row.TaxRateId, row.IsActive);

    public static async Task<ServiceItemRow?> LoadRowAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<ServiceItemRow>(new CommandDefinition(
            "SELECT Id, CategoryId, DepartmentId, ItemKind, CountsTowardCapacity, NameAr, NameEn, TaxRateId, IsActive FROM pricing.ServiceItems WHERE Id = @Id",
            new { Id = id },
            transaction,
            cancellationToken: ct));
        return row;
    }
}

internal sealed class GetServiceItemsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetServiceItemsQuery, ServiceItemPageDto>
{
    public async Task<Result<ServiceItemPageDto>> Handle(GetServiceItemsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = PricingData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.CategoryId is { } categoryId)
        {
            conditions.Add("CategoryId = @CategoryId");
            parameters.Add("CategoryId", categoryId);
        }

        if (query.DepartmentId is { } departmentId)
        {
            conditions.Add("DepartmentId = @DepartmentId");
            parameters.Add("DepartmentId", departmentId);
        }

        if (query.ItemKind is { } itemKind)
        {
            conditions.Add("ItemKind = @ItemKind");
            parameters.Add("ItemKind", itemKind);
        }

        if (query.IsActive is { } isActive)
        {
            conditions.Add("IsActive = @IsActive");
            parameters.Add("IsActive", isActive);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.ServiceItems" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<ServiceItemRow>(new CommandDefinition(
            $"""
             SELECT Id, CategoryId, DepartmentId, ItemKind, CountsTowardCapacity, NameAr, NameEn, TaxRateId, IsActive
             FROM pricing.ServiceItems
             {whereSql}
             ORDER BY Id
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var items = rows.Select(ServiceItemData.Map).ToList();
        return Result<ServiceItemPageDto>.Success(new ServiceItemPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetServiceItemByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetServiceItemByIdQuery, ServiceItemDto>
{
    public async Task<Result<ServiceItemDto>> Handle(GetServiceItemByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await ServiceItemData.LoadRowAsync(connection, null, query.Id, ct);
        if (row is null)
        {
            return Result<ServiceItemDto>.Failure(PricingData.NotFound("SERVICE_ITEM_NOT_FOUND", "فئة الخدمة غير موجودة."));
        }

        return Result<ServiceItemDto>.Success(ServiceItemData.Map(row));
    }
}

internal sealed class CreateServiceItemHandler(
    IUnitOfWork unitOfWork,
    IPlatformDirectory platformDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateServiceItemCommand, ServiceItemDto>
{
    public async Task<Result<ServiceItemDto>> Handle(CreateServiceItemCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var nameAr = (req.NameAr ?? string.Empty).Trim();
        if (nameAr.Length is 0 or > 100)
            return Result<ServiceItemDto>.Failure(PricingData.Validation("اسم الخدمة بالعربي مطلوب (حتى 100 حرف)."));

        var (nameEn, nameEnErr) = PricingData.OptionalText(req.NameEn, 100, "الاسم بالإنجليزي");
        if (nameEnErr is not null)
            return Result<ServiceItemDto>.Failure(nameEnErr);

        var itemKind = req.ItemKind ?? 1;
        if (itemKind is not (1 or 2))
            return Result<ServiceItemDto>.Failure(PricingData.Validation("نوع الخدمة لازم يكون 1 (إضافة) أو 2 (مرافق)."));

        if (req.DepartmentId is { } deptId && await platformDirectory.FindDepartmentAsync(deptId, ct) is null)
            return Result<ServiceItemDto>.Failure(PricingData.Validation("القسم غير موجود."));

        if (req.TaxRateId is { } taxRateId)
        {
            var taxRates = await platformDirectory.GetTaxRatesAsync(ct);
            if (!taxRates.Any(t => t.Id == taxRateId))
                return Result<ServiceItemDto>.Failure(PricingData.Validation("فئة الضريبة غير موجودة."));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        if (req.CategoryId is { } catId)
        {
            var catExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM pricing.ServiceCategories WHERE Id = @Id",
                new { Id = catId }, transaction, cancellationToken: ct));
            if (catExists == 0)
                return Result<ServiceItemDto>.Failure(PricingData.Validation("فئة الخدمة غير موجودة."));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO pricing.ServiceItems
                (CategoryId, DepartmentId, ItemKind, CountsTowardCapacity, NameAr, NameEn, TaxRateId, IsActive)
            OUTPUT INSERTED.Id
            VALUES
                (@CategoryId, @DepartmentId, @ItemKind, @CountsTowardCapacity, @NameAr, @NameEn, @TaxRateId, @IsActive)
            """,
            new
            {
                req.CategoryId,
                req.DepartmentId,
                ItemKind = itemKind,
                CountsTowardCapacity = req.CountsTowardCapacity ?? false,
                NameAr = nameAr,
                NameEn = nameEn,
                req.TaxRateId,
                IsActive = req.IsActive ?? true
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "ServiceItem", id.ToString(), $"إنشاء خدمة: {nameAr}", ct);

        var created = await ServiceItemData.LoadRowAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created service item could not be reloaded.");
        return Result<ServiceItemDto>.Success(ServiceItemData.Map(created));
    }
}

internal sealed class UpdateServiceItemHandler(
    IUnitOfWork unitOfWork,
    IPlatformDirectory platformDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateServiceItemCommand, ServiceItemDto>
{
    public async Task<Result<ServiceItemDto>> Handle(UpdateServiceItemCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var nameAr = (req.NameAr ?? string.Empty).Trim();
        if (nameAr.Length is 0 or > 100)
            return Result<ServiceItemDto>.Failure(PricingData.Validation("اسم الخدمة بالعربي مطلوب (حتى 100 حرف)."));

        var (nameEn, nameEnErr) = PricingData.OptionalText(req.NameEn, 100, "الاسم بالإنجليزي");
        if (nameEnErr is not null)
            return Result<ServiceItemDto>.Failure(nameEnErr);

        var itemKind = req.ItemKind ?? 1;
        if (itemKind is not (1 or 2))
            return Result<ServiceItemDto>.Failure(PricingData.Validation("نوع الخدمة لازم يكون 1 (إضافة) أو 2 (مرافق)."));

        if (req.DepartmentId is { } deptId && await platformDirectory.FindDepartmentAsync(deptId, ct) is null)
            return Result<ServiceItemDto>.Failure(PricingData.Validation("القسم غير موجود."));

        if (req.TaxRateId is { } taxRateId)
        {
            var taxRates = await platformDirectory.GetTaxRatesAsync(ct);
            if (!taxRates.Any(t => t.Id == taxRateId))
                return Result<ServiceItemDto>.Failure(PricingData.Validation("فئة الضريبة غير موجودة."));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await ServiceItemData.LoadRowAsync(connection, transaction, command.ServiceItemId, ct);
        if (existing is null)
            return Result<ServiceItemDto>.Failure(PricingData.NotFound("SERVICE_ITEM_NOT_FOUND", "الخدمة غير موجودة."));

        if (req.CategoryId is { } catId)
        {
            var catExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM pricing.ServiceCategories WHERE Id = @Id",
                new { Id = catId }, transaction, cancellationToken: ct));
            if (catExists == 0)
                return Result<ServiceItemDto>.Failure(PricingData.Validation("فئة الخدمة غير موجودة."));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE pricing.ServiceItems
            SET CategoryId = @CategoryId,
                DepartmentId = @DepartmentId,
                ItemKind = @ItemKind,
                CountsTowardCapacity = @CountsTowardCapacity,
                NameAr = @NameAr,
                NameEn = @NameEn,
                TaxRateId = @TaxRateId,
                IsActive = @IsActive
            WHERE Id = @Id
            """,
            new
            {
                Id = command.ServiceItemId,
                req.CategoryId,
                req.DepartmentId,
                ItemKind = itemKind,
                CountsTowardCapacity = req.CountsTowardCapacity ?? existing.CountsTowardCapacity,
                NameAr = nameAr,
                NameEn = nameEn,
                req.TaxRateId,
                req.IsActive
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "ServiceItem", command.ServiceItemId.ToString(), $"تعديل خدمة: {nameAr}", ct);

        var updated = await ServiceItemData.LoadRowAsync(connection, transaction, command.ServiceItemId, ct)
            ?? throw new InvalidOperationException("The updated service item could not be reloaded.");
        return Result<ServiceItemDto>.Success(ServiceItemData.Map(updated));
    }
}
