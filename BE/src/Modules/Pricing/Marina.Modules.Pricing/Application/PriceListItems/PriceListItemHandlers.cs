using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.PriceListItems;

public sealed record GetPriceListItemsQuery(
    int? Page,
    int? PageSize,
    int? AssetTypeId,
    int? AssetId,
    int? DurationId) : IQuery<PriceListItemPageDto>;

public sealed record GetPriceListItemByIdQuery(int Id) : IQuery<PriceListItemDto>;

public sealed record CreatePriceListItemCommand(int ActorUserId, CreatePriceListItemRequest Request) : ICommand<PriceListItemDto>;

public sealed record UpdatePriceListItemCommand(int ActorUserId, int Id, UpdatePriceListItemRequest Request) : ICommand<PriceListItemDto>;

internal sealed class PriceListItemRow
{
    public int Id { get; set; }
    public int AssetTypeId { get; set; }
    public int? AssetId { get; set; }
    public int DurationId { get; set; }
    public decimal Amount { get; set; }
    public decimal? OvertimeRatePerMinute { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CreatedBy { get; set; }
}

internal static class PriceListItemData
{
    public static PriceListItemDto Map(PriceListItemRow row) =>
        new(row.Id, row.AssetTypeId, row.AssetId, row.DurationId, row.Amount, row.OvertimeRatePerMinute,
            row.EffectiveFrom, row.EffectiveTo, row.CreatedAt, row.CreatedBy);

    public static async Task<PriceListItemRow?> LoadRowAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<PriceListItemRow>(new CommandDefinition(
            """
            SELECT Id, AssetTypeId, AssetId, DurationId, Amount, OvertimeRatePerMinute,
                   EffectiveFrom, EffectiveTo, CreatedAt, CreatedBy
            FROM pricing.PriceListItems
            WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));

    public static async Task<Error?> ValidateAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction transaction,
        IFleetDirectory fleetDirectory,
        int assetTypeId,
        int? assetId,
        int durationId,
        decimal amount,
        decimal? overtimeRatePerMinute,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        CancellationToken ct)
    {
        if (amount < 0)
            return PricingData.Validation("السعر لا يمكن أن يكون سالبًا.");
        if (overtimeRatePerMinute is < 0)
            return PricingData.Validation("سعر الدقيقة الإضافية لا يمكن أن يكون سالبًا.");

        if (PricingData.DateRange(effectiveFrom, effectiveTo, "تاريخ النهاية لا يسبق تاريخ البداية.") is { } dateErr)
            return dateErr;

        var assetType = await fleetDirectory.FindAssetTypeAsync(assetTypeId, ct);
        if (assetType is null)
            return PricingData.Validation("نوع الأصل غير موجود.");

        if (assetId is { } aId)
        {
            var asset = await fleetDirectory.FindAssetAsync(aId, ct);
            if (asset is null)
                return PricingData.Validation("الأصل غير موجود.");
            if (asset.AssetTypeId != assetTypeId)
                return PricingData.Validation("الأصل لا يتبع نوع الأصل المحدد.");
        }

        var durExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.Durations WHERE Id = @Id",
            new { Id = durationId }, transaction, cancellationToken: ct));
        if (durExists == 0)
            return PricingData.Validation("المدة غير موجودة.");

        return null;
    }
}

internal sealed class GetPriceListItemsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPriceListItemsQuery, PriceListItemPageDto>
{
    public async Task<Result<PriceListItemPageDto>> Handle(GetPriceListItemsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = PricingData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AssetTypeId is { } assetTypeId)
        {
            conditions.Add("AssetTypeId = @AssetTypeId");
            parameters.Add("AssetTypeId", assetTypeId);
        }

        if (query.AssetId is { } assetId)
        {
            conditions.Add("AssetId = @AssetId");
            parameters.Add("AssetId", assetId);
        }

        if (query.DurationId is { } durationId)
        {
            conditions.Add("DurationId = @DurationId");
            parameters.Add("DurationId", durationId);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.PriceListItems" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<PriceListItemRow>(new CommandDefinition(
            $"""
             SELECT Id, AssetTypeId, AssetId, DurationId, Amount, OvertimeRatePerMinute,
                    EffectiveFrom, EffectiveTo, CreatedAt, CreatedBy
             FROM pricing.PriceListItems
             {whereSql}
             ORDER BY EffectiveFrom DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<PriceListItemPageDto>.Success(
            new PriceListItemPageDto(rows.Select(PriceListItemData.Map).ToList(), page, pageSize, totalCount));
    }
}

internal sealed class GetPriceListItemByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPriceListItemByIdQuery, PriceListItemDto>
{
    public async Task<Result<PriceListItemDto>> Handle(GetPriceListItemByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await PriceListItemData.LoadRowAsync(connection, null, query.Id, ct);
        return row is null
            ? Result<PriceListItemDto>.Failure(PricingData.NotFound("PRICE_LIST_ITEM_NOT_FOUND", "بند قائمة الأسعار غير موجود."))
            : Result<PriceListItemDto>.Success(PriceListItemData.Map(row));
    }
}

internal sealed class CreatePriceListItemHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreatePriceListItemCommand, PriceListItemDto>
{
    public async Task<Result<PriceListItemDto>> Handle(CreatePriceListItemCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        if (await PriceListItemData.ValidateAsync(
                connection, transaction, fleetDirectory,
                req.AssetTypeId, req.AssetId, req.DurationId, req.Amount, req.OvertimeRatePerMinute,
                req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<PriceListItemDto>.Failure(err);

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO pricing.PriceListItems
                (AssetTypeId, AssetId, DurationId, Amount, OvertimeRatePerMinute, EffectiveFrom, EffectiveTo, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@AssetTypeId, @AssetId, @DurationId, @Amount, @OvertimeRatePerMinute, @EffectiveFrom, @EffectiveTo, @CreatedBy)
            """,
            new
            {
                req.AssetTypeId,
                req.AssetId,
                req.DurationId,
                Amount = MoneyMath.Round(req.Amount),
                OvertimeRatePerMinute = req.OvertimeRatePerMinute is { } ot ? MoneyMath.Round(ot) : (decimal?)null,
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date,
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "PriceListItem", id.ToString(),
            $"إضافة سعر نوع أصل #{req.AssetTypeId} لمدة #{req.DurationId}", ct);

        var created = await PriceListItemData.LoadRowAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created price list item could not be reloaded.");
        return Result<PriceListItemDto>.Success(PriceListItemData.Map(created));
    }
}

internal sealed class UpdatePriceListItemHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdatePriceListItemCommand, PriceListItemDto>
{
    public async Task<Result<PriceListItemDto>> Handle(UpdatePriceListItemCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await PriceListItemData.LoadRowAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<PriceListItemDto>.Failure(PricingData.NotFound("PRICE_LIST_ITEM_NOT_FOUND", "بند قائمة الأسعار غير موجود."));

        if (await PriceListItemData.ValidateAsync(
                connection, transaction, fleetDirectory,
                req.AssetTypeId, req.AssetId, req.DurationId, req.Amount, req.OvertimeRatePerMinute,
                req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<PriceListItemDto>.Failure(err);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE pricing.PriceListItems
            SET AssetTypeId = @AssetTypeId,
                AssetId = @AssetId,
                DurationId = @DurationId,
                Amount = @Amount,
                OvertimeRatePerMinute = @OvertimeRatePerMinute,
                EffectiveFrom = @EffectiveFrom,
                EffectiveTo = @EffectiveTo
            WHERE Id = @Id
            """,
            new
            {
                Id = command.Id,
                req.AssetTypeId,
                req.AssetId,
                req.DurationId,
                Amount = MoneyMath.Round(req.Amount),
                OvertimeRatePerMinute = req.OvertimeRatePerMinute is { } ot ? MoneyMath.Round(ot) : (decimal?)null,
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "PriceListItem", command.Id.ToString(),
            $"تعديل بند قائمة الأسعار #{command.Id}", ct);

        var updated = await PriceListItemData.LoadRowAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The updated price list item could not be reloaded.");
        return Result<PriceListItemDto>.Success(PriceListItemData.Map(updated));
    }
}
