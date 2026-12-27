using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.RevenueShareRules;

public sealed record GetRevenueShareRulesQuery(
    int? Page,
    int? PageSize,
    int? AssetTypeId,
    int? AssetId) : IQuery<RevenueShareRulePageDto>;

public sealed record GetRevenueShareRuleByIdQuery(int Id) : IQuery<RevenueShareRuleDto>;

public sealed record CreateRevenueShareRuleCommand(int ActorUserId, CreateRevenueShareRuleRequest Request) : ICommand<RevenueShareRuleDto>;

public sealed record UpdateRevenueShareRuleCommand(int ActorUserId, int Id, UpdateRevenueShareRuleRequest Request) : ICommand<RevenueShareRuleDto>;

internal sealed class RevenueShareRuleRow
{
    public int Id { get; set; }
    public int? AssetTypeId { get; set; }
    public int? AssetId { get; set; }
    public decimal MarinaSharePercent { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
}

internal static class RevenueShareRuleData
{
    public static RevenueShareRuleDto Map(RevenueShareRuleRow row) =>
        new(row.Id, row.AssetTypeId, row.AssetId, row.MarinaSharePercent, row.EffectiveFrom, row.EffectiveTo);

    public static async Task<RevenueShareRuleRow?> LoadRowAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<RevenueShareRuleRow>(new CommandDefinition(
            "SELECT Id, AssetTypeId, AssetId, MarinaSharePercent, EffectiveFrom, EffectiveTo FROM pricing.RevenueShareRules WHERE Id = @Id",
            new { Id = id }, transaction, cancellationToken: ct));

    public static async Task<Error?> ValidateAsync(
        IFleetDirectory fleetDirectory,
        int? assetTypeId,
        int? assetId,
        decimal marinaSharePercent,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        CancellationToken ct)
    {
        if (marinaSharePercent is < 0 or > 100)
            return PricingData.Validation("نسبة حصة المرسى لازم تكون بين 0 و 100.");

        if (PricingData.DateRange(effectiveFrom, effectiveTo, "تاريخ النهاية لا يسبق تاريخ البداية.") is { } dateErr)
            return dateErr;

        if (assetTypeId is { } atId && await fleetDirectory.FindAssetTypeAsync(atId, ct) is null)
            return PricingData.Validation("نوع الأصل غير موجود.");

        if (assetId is { } aId && await fleetDirectory.FindAssetAsync(aId, ct) is null)
            return PricingData.Validation("الأصل غير موجود.");

        return null;
    }
}

internal sealed class GetRevenueShareRulesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetRevenueShareRulesQuery, RevenueShareRulePageDto>
{
    public async Task<Result<RevenueShareRulePageDto>> Handle(GetRevenueShareRulesQuery query, CancellationToken ct)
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

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM pricing.RevenueShareRules" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<RevenueShareRuleRow>(new CommandDefinition(
            $"""
             SELECT Id, AssetTypeId, AssetId, MarinaSharePercent, EffectiveFrom, EffectiveTo
             FROM pricing.RevenueShareRules
             {whereSql}
             ORDER BY EffectiveFrom DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<RevenueShareRulePageDto>.Success(
            new RevenueShareRulePageDto(rows.Select(RevenueShareRuleData.Map).ToList(), page, pageSize, totalCount));
    }
}

internal sealed class GetRevenueShareRuleByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetRevenueShareRuleByIdQuery, RevenueShareRuleDto>
{
    public async Task<Result<RevenueShareRuleDto>> Handle(GetRevenueShareRuleByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await RevenueShareRuleData.LoadRowAsync(connection, null, query.Id, ct);
        return row is null
            ? Result<RevenueShareRuleDto>.Failure(PricingData.NotFound("REVENUE_SHARE_RULE_NOT_FOUND", "قاعدة تقاسم الإيراد غير موجودة."))
            : Result<RevenueShareRuleDto>.Success(RevenueShareRuleData.Map(row));
    }
}

internal sealed class CreateRevenueShareRuleHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateRevenueShareRuleCommand, RevenueShareRuleDto>
{
    public async Task<Result<RevenueShareRuleDto>> Handle(CreateRevenueShareRuleCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (await RevenueShareRuleData.ValidateAsync(
                fleetDirectory, req.AssetTypeId, req.AssetId, req.MarinaSharePercent, req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<RevenueShareRuleDto>.Failure(err);

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO pricing.RevenueShareRules (AssetTypeId, AssetId, MarinaSharePercent, EffectiveFrom, EffectiveTo)
            OUTPUT INSERTED.Id
            VALUES (@AssetTypeId, @AssetId, @MarinaSharePercent, @EffectiveFrom, @EffectiveTo)
            """,
            new
            {
                req.AssetTypeId,
                req.AssetId,
                MarinaSharePercent = MoneyMath.Round(req.MarinaSharePercent),
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "RevenueShareRule", id.ToString(),
            $"إضافة قاعدة تقاسم إيراد #{id}", ct);

        var created = await RevenueShareRuleData.LoadRowAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created revenue share rule could not be reloaded.");
        return Result<RevenueShareRuleDto>.Success(RevenueShareRuleData.Map(created));
    }
}

internal sealed class UpdateRevenueShareRuleHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateRevenueShareRuleCommand, RevenueShareRuleDto>
{
    public async Task<Result<RevenueShareRuleDto>> Handle(UpdateRevenueShareRuleCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await RevenueShareRuleData.LoadRowAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<RevenueShareRuleDto>.Failure(PricingData.NotFound("REVENUE_SHARE_RULE_NOT_FOUND", "قاعدة تقاسم الإيراد غير موجودة."));

        if (await RevenueShareRuleData.ValidateAsync(
                fleetDirectory, req.AssetTypeId, req.AssetId, req.MarinaSharePercent, req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<RevenueShareRuleDto>.Failure(err);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE pricing.RevenueShareRules
            SET AssetTypeId = @AssetTypeId,
                AssetId = @AssetId,
                MarinaSharePercent = @MarinaSharePercent,
                EffectiveFrom = @EffectiveFrom,
                EffectiveTo = @EffectiveTo
            WHERE Id = @Id
            """,
            new
            {
                Id = command.Id,
                req.AssetTypeId,
                req.AssetId,
                MarinaSharePercent = MoneyMath.Round(req.MarinaSharePercent),
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "RevenueShareRule", command.Id.ToString(),
            $"تعديل قاعدة تقاسم إيراد #{command.Id}", ct);

        var updated = await RevenueShareRuleData.LoadRowAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The updated revenue share rule could not be reloaded.");
        return Result<RevenueShareRuleDto>.Success(RevenueShareRuleData.Map(updated));
    }
}
