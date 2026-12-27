using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Pricing.Application.CommissionRules;

public sealed record GetCommissionRulesQuery(
    int? Page,
    int? PageSize,
    byte? AppliesTo,
    int? AssetTypeId,
    int? AssetId) : IQuery<CommissionRulePageDto>;

public sealed record GetCommissionRuleByIdQuery(int Id) : IQuery<CommissionRuleDto>;

public sealed record CreateCommissionRuleCommand(int ActorUserId, CreateCommissionRuleRequest Request) : ICommand<CommissionRuleDto>;

public sealed record UpdateCommissionRuleCommand(int ActorUserId, int Id, UpdateCommissionRuleRequest Request) : ICommand<CommissionRuleDto>;

internal sealed class CommissionRuleRow
{
    public int Id { get; set; }
    public byte AppliesTo { get; set; }
    public int? AssetTypeId { get; set; }
    public int? AssetId { get; set; }
    public int? DurationId { get; set; }
    public byte CalcMethod { get; set; }
    public decimal Value { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
}

internal static class CommissionRuleData
{
    public static CommissionRuleDto Map(CommissionRuleRow row) =>
        new(row.Id, row.AppliesTo, row.AssetTypeId, row.AssetId, row.DurationId, row.CalcMethod, row.Value, row.EffectiveFrom, row.EffectiveTo);

    public static async Task<CommissionRuleRow?> LoadRowAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<CommissionRuleRow>(new CommandDefinition(
            """
            SELECT Id, AppliesTo, AssetTypeId, AssetId, DurationId, CalcMethod, Value, EffectiveFrom, EffectiveTo
            FROM pricing.CommissionRules
            WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));

    public static async Task<Error?> ValidateAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction transaction,
        IFleetDirectory fleetDirectory,
        byte appliesTo,
        int? assetTypeId,
        int? assetId,
        int? durationId,
        byte calcMethod,
        decimal value,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        CancellationToken ct)
    {
        if (appliesTo is < 1 or > 3)
            return PricingData.Validation("الجهة المستفيدة من العمولة لازم تكون 1 (كاشير داخلي) أو 2 (كاشير خارجي) أو 3 (سائق).");

        if (calcMethod is not (1 or 2))
            return PricingData.Validation("طريقة الحساب لازم تكون 1 (نسبة) أو 2 (مبلغ ثابت).");

        if (value < 0 || (calcMethod == 1 && value > 100))
            return PricingData.Validation(calcMethod == 1 ? "نسبة العمولة لازم تكون بين 0 و 100." : "مبلغ العمولة لا يمكن أن يكون سالبًا.");

        if (PricingData.DateRange(effectiveFrom, effectiveTo, "تاريخ النهاية لا يسبق تاريخ البداية.") is { } dateErr)
            return dateErr;

        if (assetTypeId is { } atId && await fleetDirectory.FindAssetTypeAsync(atId, ct) is null)
            return PricingData.Validation("نوع الأصل غير موجود.");

        if (assetId is { } aId && await fleetDirectory.FindAssetAsync(aId, ct) is null)
            return PricingData.Validation("الأصل غير موجود.");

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

internal sealed class GetCommissionRulesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetCommissionRulesQuery, CommissionRulePageDto>
{
    public async Task<Result<CommissionRulePageDto>> Handle(GetCommissionRulesQuery query, CancellationToken ct)
    {
        var (page, pageSize) = PricingData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AppliesTo is { } appliesTo)
        {
            conditions.Add("AppliesTo = @AppliesTo");
            parameters.Add("AppliesTo", appliesTo);
        }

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
            "SELECT COUNT(1) FROM pricing.CommissionRules" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<CommissionRuleRow>(new CommandDefinition(
            $"""
             SELECT Id, AppliesTo, AssetTypeId, AssetId, DurationId, CalcMethod, Value, EffectiveFrom, EffectiveTo
             FROM pricing.CommissionRules
             {whereSql}
             ORDER BY EffectiveFrom DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<CommissionRulePageDto>.Success(
            new CommissionRulePageDto(rows.Select(CommissionRuleData.Map).ToList(), page, pageSize, totalCount));
    }
}

internal sealed class GetCommissionRuleByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetCommissionRuleByIdQuery, CommissionRuleDto>
{
    public async Task<Result<CommissionRuleDto>> Handle(GetCommissionRuleByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await CommissionRuleData.LoadRowAsync(connection, null, query.Id, ct);
        return row is null
            ? Result<CommissionRuleDto>.Failure(PricingData.NotFound("COMMISSION_RULE_NOT_FOUND", "قاعدة العمولة غير موجودة."))
            : Result<CommissionRuleDto>.Success(CommissionRuleData.Map(row));
    }
}

internal sealed class CreateCommissionRuleHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateCommissionRuleCommand, CommissionRuleDto>
{
    public async Task<Result<CommissionRuleDto>> Handle(CreateCommissionRuleCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        if (await CommissionRuleData.ValidateAsync(
                connection, transaction, fleetDirectory,
                req.AppliesTo, req.AssetTypeId, req.AssetId, req.DurationId,
                req.CalcMethod, req.Value, req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<CommissionRuleDto>.Failure(err);

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO pricing.CommissionRules
                (AppliesTo, AssetTypeId, AssetId, DurationId, CalcMethod, Value, EffectiveFrom, EffectiveTo)
            OUTPUT INSERTED.Id
            VALUES
                (@AppliesTo, @AssetTypeId, @AssetId, @DurationId, @CalcMethod, @Value, @EffectiveFrom, @EffectiveTo)
            """,
            new
            {
                req.AppliesTo,
                req.AssetTypeId,
                req.AssetId,
                req.DurationId,
                req.CalcMethod,
                Value = MoneyMath.Round(req.Value),
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "CommissionRule", id.ToString(),
            $"إضافة قاعدة عمولة #{id}", ct);

        var created = await CommissionRuleData.LoadRowAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created commission rule could not be reloaded.");
        return Result<CommissionRuleDto>.Success(CommissionRuleData.Map(created));
    }
}

internal sealed class UpdateCommissionRuleHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateCommissionRuleCommand, CommissionRuleDto>
{
    public async Task<Result<CommissionRuleDto>> Handle(UpdateCommissionRuleCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await CommissionRuleData.LoadRowAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<CommissionRuleDto>.Failure(PricingData.NotFound("COMMISSION_RULE_NOT_FOUND", "قاعدة العمولة غير موجودة."));

        if (await CommissionRuleData.ValidateAsync(
                connection, transaction, fleetDirectory,
                req.AppliesTo, req.AssetTypeId, req.AssetId, req.DurationId,
                req.CalcMethod, req.Value, req.EffectiveFrom, req.EffectiveTo, ct) is { } err)
            return Result<CommissionRuleDto>.Failure(err);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE pricing.CommissionRules
            SET AppliesTo = @AppliesTo,
                AssetTypeId = @AssetTypeId,
                AssetId = @AssetId,
                DurationId = @DurationId,
                CalcMethod = @CalcMethod,
                Value = @Value,
                EffectiveFrom = @EffectiveFrom,
                EffectiveTo = @EffectiveTo
            WHERE Id = @Id
            """,
            new
            {
                Id = command.Id,
                req.AppliesTo,
                req.AssetTypeId,
                req.AssetId,
                req.DurationId,
                req.CalcMethod,
                Value = MoneyMath.Round(req.Value),
                EffectiveFrom = req.EffectiveFrom.Date,
                EffectiveTo = req.EffectiveTo?.Date
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "CommissionRule", command.Id.ToString(),
            $"تعديل قاعدة عمولة #{command.Id}", ct);

        var updated = await CommissionRuleData.LoadRowAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The updated commission rule could not be reloaded.");
        return Result<CommissionRuleDto>.Success(CommissionRuleData.Map(updated));
    }
}
