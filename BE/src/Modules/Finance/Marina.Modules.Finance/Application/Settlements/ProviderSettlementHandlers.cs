using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.Settlements;

public sealed record GetProviderSettlementsQuery(int? Page, int? PageSize, int? PaymentMethodId) : IQuery<ProviderSettlementPageDto>;

public sealed record CreateProviderSettlementCommand(int ActorUserId, CreateProviderSettlementRequest Request) : ICommand<ProviderSettlementDto>;

internal sealed class GetProviderSettlementsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetProviderSettlementsQuery, ProviderSettlementPageDto>
{
    public async Task<Result<ProviderSettlementPageDto>> Handle(GetProviderSettlementsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FinanceData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.PaymentMethodId is { } pmId) { conditions.Add("PaymentMethodId = @PaymentMethodId"); parameters.Add("PaymentMethodId", pmId); }
        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.ProviderSettlements" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<ProviderSettlementDto>(new CommandDefinition(
            $"""
             SELECT Id, PaymentMethodId, FromAccountId, ToBankAccountId, GrossAmount, FeeAmount, NetAmount, SettledOn, ReferenceNo, Notes
             FROM fin.ProviderSettlements
             {whereSql}
             ORDER BY SettledOn DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<ProviderSettlementPageDto>.Success(new ProviderSettlementPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class CreateProviderSettlementHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateProviderSettlementCommand, ProviderSettlementDto>
{
    public async Task<Result<ProviderSettlementDto>> Handle(CreateProviderSettlementCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.PaymentIds is null || req.PaymentIds.Count == 0)
            return Result<ProviderSettlementDto>.Failure(FinanceData.Validation("لازم اختيار دفعة واحدة على الأقل للتسوية."));
        if (req.FeeAmount < 0)
            return Result<ProviderSettlementDto>.Failure(FinanceData.Validation("رسوم المزود لا يمكن أن تكون سالبة."));
        if (req.FromAccountId == req.ToBankAccountId)
            return Result<ProviderSettlementDto>.Failure(FinanceData.Validation("حساب المحفظة وحساب البنك لازم يكونوا مختلفين."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;
        var paymentIds = req.PaymentIds.Distinct().ToArray();

        var payments = (await connection.QueryAsync<(int Id, decimal Amount, int PaymentMethodId, byte Status)>(new CommandDefinition(
            "SELECT Id, Amount, PaymentMethodId, Status FROM fin.Payments WHERE Id IN @Ids",
            new { Ids = paymentIds }, transaction, cancellationToken: ct))).AsList();

        if (payments.Count != paymentIds.Length)
            return Result<ProviderSettlementDto>.Failure(FinanceData.Validation("بعض الدفعات المختارة غير موجودة."));
        if (payments.Any(p => p.PaymentMethodId != req.PaymentMethodId || p.Amount <= 0))
            return Result<ProviderSettlementDto>.Failure(FinanceData.Validation("الدفعات لازم تطابق وسيلة الدفع وتكون موجبة."));

        var alreadySettled = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.SettlementPayments WHERE PaymentId IN @Ids",
            new { Ids = paymentIds }, transaction, cancellationToken: ct));
        if (alreadySettled > 0)
            return Result<ProviderSettlementDto>.Failure(FinanceData.Conflict("PAYMENT_ALREADY_SETTLED", "بعض الدفعات تمت تسويتها مسبقًا."));

        var gross = MoneyMath.Round(payments.Sum(p => p.Amount));
        var fee = MoneyMath.Round(req.FeeAmount);
        var net = MoneyMath.Round(gross - fee);
        if (net < 0)
            return Result<ProviderSettlementDto>.Failure(FinanceData.Validation("الرسوم لا يمكن أن تتجاوز إجمالي التسوية."));

        var settledOn = (req.SettledOn ?? clock.UtcNow).Date;
        var now = clock.UtcNow;

        var settlementId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.ProviderSettlements
                (PaymentMethodId, FromAccountId, ToBankAccountId, GrossAmount, FeeAmount, NetAmount, SettledOn, ReferenceNo, Notes)
            OUTPUT INSERTED.Id
            VALUES
                (@PaymentMethodId, @FromAccountId, @ToBankAccountId, @GrossAmount, @FeeAmount, @NetAmount, @SettledOn, @ReferenceNo, @Notes)
            """,
            new
            {
                req.PaymentMethodId,
                req.FromAccountId,
                req.ToBankAccountId,
                GrossAmount = gross,
                FeeAmount = fee,
                NetAmount = net,
                SettledOn = settledOn,
                ReferenceNo = FinanceData.NormalizeOptional(req.ReferenceNo),
                Notes = FinanceData.NormalizeOptional(req.Notes)
            },
            transaction, cancellationToken: ct));

        foreach (var pid in paymentIds)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO fin.SettlementPayments (SettlementId, PaymentId) VALUES (@SettlementId, @PaymentId)",
                new { SettlementId = settlementId, PaymentId = pid },
                transaction, cancellationToken: ct));

            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE fin.Payments SET Status = 2, MoneyAccountId = COALESCE(MoneyAccountId, @FromAccountId) WHERE Id = @Id AND Status = 1",
                new { Id = pid, req.FromAccountId },
                transaction, cancellationToken: ct));
        }

        // Transfer net from provider wallet to bank
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.MoneyTransactions
                (MoneyAccountId, Amount, TransactionType, ProviderSettlementId, Description, OccurredAt, CreatedBy)
            VALUES
                (@FromAccountId, @NegNet, 5, @SettlementId, @Desc, @Now, @UserId),
                (@ToBankAccountId, @PosNet, 5, @SettlementId, @Desc, @Now, @UserId)
            """,
            new
            {
                req.FromAccountId,
                req.ToBankAccountId,
                NegNet = -net,
                PosNet = net,
                SettlementId = settlementId,
                Desc = $"تسوية مزود دفع #{settlementId}",
                Now = now,
                UserId = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "ProviderSettlement", settlementId.ToString(),
            $"تسوية مزود دفع #{settlementId} بصافي {net:0.00}", ct);

        var created = await connection.QuerySingleAsync<ProviderSettlementDto>(new CommandDefinition(
            "SELECT Id, PaymentMethodId, FromAccountId, ToBankAccountId, GrossAmount, FeeAmount, NetAmount, SettledOn, ReferenceNo, Notes FROM fin.ProviderSettlements WHERE Id = @Id",
            new { Id = settlementId }, transaction, cancellationToken: ct));

        return Result<ProviderSettlementDto>.Success(created);
    }
}
