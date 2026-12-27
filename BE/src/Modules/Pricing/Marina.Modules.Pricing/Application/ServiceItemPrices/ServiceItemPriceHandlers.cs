using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.ServiceItemPrices;

public sealed record GetServiceItemPricesQuery(
    int? Page,
    int? PageSize,
    int? ServiceItemId,
    int? DurationId) : IQuery<ServiceItemPricePageDto>;

public sealed record GetServiceItemPriceByIdQuery(int Id) : IQuery<ServiceItemPriceDto>;

public sealed record CreateServiceItemPriceCommand(int ActorUserId, CreateServiceItemPriceRequest Request) : ICommand<ServiceItemPriceDto>;

public sealed record UpdateServiceItemPriceCommand(int ActorUserId, int Id, UpdateServiceItemPriceRequest Request) : ICommand<ServiceItemPriceDto>;

internal sealed class ServiceItemPriceRow
{
    public int Id { get; set; }
    public int ServiceItemId { get; set; }
    public int? DurationId { get; set; }
    public decimal Amount { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
}

internal static class ServiceItemPriceData
{
    public static ServiceItemPriceDto Map(ServiceItemPriceRow row) =>
        new(row.Id, row.ServiceItemId, row.DurationId, row.Amount, row.EffectiveFrom, row.EffectiveTo);

    public static async Task<ServiceItemPriceRow?> LoadRowAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<ServiceItemPriceRow>(new CommandDefinition(
            "SELECT Id, ServiceItemId, DurationId, Amount, EffectiveFrom, EffectiveTo FROM pricing.ServiceItemPrices WHERE Id = @Id",
            new { Id = id }, transaction, cancellationToken: ct));

    public static async Task<Error?> ValidateAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction transaction,
        int serviceItemId,
        int? durationId,
        decimal amount,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        CancellationToken ct)
    {
        if (amount < 0)
            return PricingData.Validation("السعر لا يمكن أن يكون سالبًا.");

        if (PricingData.DateRange(effectiveFrom, effectiveTo, "تاريخ النهاية لا يسبق تاريخ البداية.") is { } dateErr)
            return dateErr;

        var itemExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.ServiceItems WHERE Id = @Id",
            new { Id = serviceItemId }, transaction, cancellationToken: ct));
        if (itemExists == 0)
            return PricingData.Validation("الخدمة غير موجودة.");

        if (durationId is { } dId)
        {
            var durExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM pricing.Durations WHERE Id = @Id",
                new { Id = dId }, transaction, cancellationToken: ct));
            if (durExists == 0)
                return PricingData.Validation("المدة غير موجودة.");
        }

        return null;
    }
}

internal sealed class GetServiceItemPricesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetServiceItemPricesQuery, ServiceItemPricePageDto>
{
    public async Task<Result<ServiceItemPricePageDto>> Handle(GetServiceItemPricesQuery query, CancellationToken ct)
    {
        var (page, pageSize) = PricingData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.ServiceItemId is { } serviceItemId)
        {
            conditions.Add("ServiceItemId = @ServiceItemId");
            parameters.Add("ServiceItemId", serviceItemId);
        }

        if (query.DurationId is { } durationId)
        {
            conditions.Add("DurationId = @DurationId");
            parameters.Add("DurationId", durationId);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.ServiceItemPrices" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<ServiceItemPriceRow>(new CommandDefinition(
            $"""
             SELECT Id, ServiceItemId, DurationId, Amount, EffectiveFrom, EffectiveTo
             FROM pricing.ServiceItemPrices
             {whereSql}
             ORDER BY EffectiveFrom DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<ServiceItemPricePageDto>.Success(
            new ServiceItemPricePageDto(rows.Select(ServiceItemPriceData.Map).ToList(), page, pageSize, totalCount));
    }
}

internal sealed class GetServiceItemPriceByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetServiceItemPriceByIdQuery, ServiceItemPriceDto>
{
    public async Task<Result<ServiceItemPriceDto>> Handle(GetServiceItemPriceByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await ServiceItemPriceData.LoadRowAsync(connection, null, query.Id, ct);
        return row is null
            ? Result<ServiceItemPriceDto>.Failure(PricingData.NotFound("SERVICE_ITEM_PRICE_NOT_FOUND", "سعر الخدمة غير موجود."))
            : Result<ServiceItemPriceDto>.Success(ServiceItemPriceData.Map(row));
    }
}

internal sealed class CreateServiceItemPriceHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CreateServiceItemPriceCommand, ServiceItemPriceDto>
{
    public async Task<Result<ServiceItemPriceDto>> Handle(CreateServiceItemPriceCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        if (await ServiceItemPriceData.ValidateAsync(
                connection, transaction, req.ServiceItemId, req.DurationId, req.Amount, req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<ServiceItemPriceDto>.Failure(err);

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO pricing.ServiceItemPrices (ServiceItemId, DurationId, Amount, EffectiveFrom, EffectiveTo)
            OUTPUT INSERTED.Id
            VALUES (@ServiceItemId, @DurationId, @Amount, @EffectiveFrom, @EffectiveTo)
            """,
            new
            {
                req.ServiceItemId,
                req.DurationId,
                Amount = MoneyMath.Round(req.Amount),
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "ServiceItemPrice", id.ToString(), $"إضافة سعر خدمة #{req.ServiceItemId}", ct);

        var created = await ServiceItemPriceData.LoadRowAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created service item price could not be reloaded.");
        return Result<ServiceItemPriceDto>.Success(ServiceItemPriceData.Map(created));
    }
}

internal sealed class UpdateServiceItemPriceHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateServiceItemPriceCommand, ServiceItemPriceDto>
{
    public async Task<Result<ServiceItemPriceDto>> Handle(UpdateServiceItemPriceCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await ServiceItemPriceData.LoadRowAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<ServiceItemPriceDto>.Failure(PricingData.NotFound("SERVICE_ITEM_PRICE_NOT_FOUND", "سعر الخدمة غير موجود."));

        if (await ServiceItemPriceData.ValidateAsync(
                connection, transaction, req.ServiceItemId, req.DurationId, req.Amount, req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<ServiceItemPriceDto>.Failure(err);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE pricing.ServiceItemPrices
            SET ServiceItemId = @ServiceItemId,
                DurationId = @DurationId,
                Amount = @Amount,
                EffectiveFrom = @EffectiveFrom,
                EffectiveTo = @EffectiveTo
            WHERE Id = @Id
            """,
            new
            {
                Id = command.Id,
                req.ServiceItemId,
                req.DurationId,
                Amount = MoneyMath.Round(req.Amount),
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "ServiceItemPrice", command.Id.ToString(), $"تعديل سعر خدمة #{req.ServiceItemId}", ct);

        var updated = await ServiceItemPriceData.LoadRowAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The updated service item price could not be reloaded.");
        return Result<ServiceItemPriceDto>.Success(ServiceItemPriceData.Map(updated));
    }
}
