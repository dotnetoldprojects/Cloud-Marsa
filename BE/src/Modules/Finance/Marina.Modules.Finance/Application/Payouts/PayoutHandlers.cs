using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Fleet.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.Payouts;

public sealed record GetOwnerPayoutsQuery(int? OwnerId) : IQuery<IReadOnlyList<OwnerPayoutDto>>;
public sealed record CreateOwnerPayoutCommand(int ActorUserId, CreateOwnerPayoutRequest Request) : ICommand<OwnerPayoutDto>;

public sealed record GetCommissionPayoutsQuery(byte? RecipientKind, int? UserId, int? DriverId) : IQuery<IReadOnlyList<CommissionPayoutDto>>;
public sealed record CreateCommissionPayoutCommand(int ActorUserId, CreateCommissionPayoutRequest Request) : ICommand<CommissionPayoutDto>;

internal sealed class GetOwnerPayoutsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetOwnerPayoutsQuery, IReadOnlyList<OwnerPayoutDto>>
{
    public async Task<Result<IReadOnlyList<OwnerPayoutDto>>> Handle(GetOwnerPayoutsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var whereSql = query.OwnerId is not null ? " WHERE OwnerId = @OwnerId" : string.Empty;
        var rows = (await connection.QueryAsync<OwnerPayoutDto>(new CommandDefinition(
            "SELECT Id, OwnerId, MoneyAccountId, PaymentMethodId, Amount, PaidAt, ReferenceNo, Notes, CreatedBy, CreatedAt FROM fin.OwnerPayouts"
            + whereSql + " ORDER BY PaidAt DESC, Id DESC",
            new { query.OwnerId }, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<OwnerPayoutDto>>.Success(rows);
    }
}

internal sealed class CreateOwnerPayoutHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateOwnerPayoutCommand, OwnerPayoutDto>
{
    public async Task<Result<OwnerPayoutDto>> Handle(CreateOwnerPayoutCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.RevenueShareLedgerIds is null || req.RevenueShareLedgerIds.Count == 0)
            return Result<OwnerPayoutDto>.Failure(FinanceData.Validation("لازم اختيار قيد واحد على الأقل للصرف."));

        if (await fleetDirectory.FindAssetOwnerAsync(req.OwnerId, ct) is null)
            return Result<OwnerPayoutDto>.Failure(FinanceData.Validation("مالك الأصل غير موجود."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;
        var ledgerIds = req.RevenueShareLedgerIds.Distinct().ToArray();

        var entries = (await connection.QueryAsync<(long Id, int OwnerId, decimal ShareAmount, byte EntryType)>(new CommandDefinition(
            "SELECT Id, OwnerId, ShareAmount, EntryType FROM fin.RevenueShareLedger WHERE Id IN @Ids",
            new { Ids = ledgerIds }, transaction, cancellationToken: ct))).AsList();

        if (entries.Count != ledgerIds.Length)
            return Result<OwnerPayoutDto>.Failure(FinanceData.Validation("بعض قيود المستحقات غير موجودة."));
        if (entries.Any(e => e.OwnerId != req.OwnerId || e.EntryType != 1))
            return Result<OwnerPayoutDto>.Failure(FinanceData.Validation("القيود لازم تخص المالك المحدد وتكون قيود استحقاق."));

        var alreadyPaid = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.OwnerPayoutLines WHERE RevenueShareLedgerId IN @Ids",
            new { Ids = ledgerIds }, transaction, cancellationToken: ct));
        if (alreadyPaid > 0)
            return Result<OwnerPayoutDto>.Failure(FinanceData.Conflict("LEDGER_ALREADY_PAID", "بعض القيود تم صرفها مسبقًا."));

        var totalAmount = MoneyMath.Round(entries.Sum(e => e.ShareAmount));
        if (totalAmount <= 0)
            return Result<OwnerPayoutDto>.Failure(FinanceData.Validation("إجمالي الصرف لازم يكون أكبر من صفر."));

        var now = clock.UtcNow;
        var payoutId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.OwnerPayouts (OwnerId, MoneyAccountId, PaymentMethodId, Amount, PaidAt, ReferenceNo, Notes, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES (@OwnerId, @MoneyAccountId, @PaymentMethodId, @Amount, @PaidAt, @ReferenceNo, @Notes, @CreatedBy)
            """,
            new
            {
                req.OwnerId,
                req.MoneyAccountId,
                req.PaymentMethodId,
                Amount = totalAmount,
                PaidAt = now,
                ReferenceNo = FinanceData.NormalizeOptional(req.ReferenceNo),
                Notes = FinanceData.NormalizeOptional(req.Notes),
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        foreach (var e in entries)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO fin.OwnerPayoutLines (PayoutId, RevenueShareLedgerId, Amount) VALUES (@PayoutId, @LedgerId, @Amount)",
                new { PayoutId = payoutId, LedgerId = e.Id, Amount = e.ShareAmount },
                transaction, cancellationToken: ct));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.MoneyTransactions (MoneyAccountId, Amount, TransactionType, Description, OccurredAt, CreatedBy)
            VALUES (@MoneyAccountId, @NegAmount, 5, @Desc, @Now, @UserId)
            """,
            new
            {
                req.MoneyAccountId,
                NegAmount = -totalAmount,
                Desc = $"صرف مستحقات مالك #{req.OwnerId} (سند #{payoutId})",
                Now = now,
                UserId = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "OwnerPayout", payoutId.ToString(),
            $"صرف مستحقات مالك #{req.OwnerId} بمبلغ {totalAmount:0.00}", ct);

        var created = await connection.QuerySingleAsync<OwnerPayoutDto>(new CommandDefinition(
            "SELECT Id, OwnerId, MoneyAccountId, PaymentMethodId, Amount, PaidAt, ReferenceNo, Notes, CreatedBy, CreatedAt FROM fin.OwnerPayouts WHERE Id = @Id",
            new { Id = payoutId }, transaction, cancellationToken: ct));
        return Result<OwnerPayoutDto>.Success(created);
    }
}

internal sealed class GetCommissionPayoutsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetCommissionPayoutsQuery, IReadOnlyList<CommissionPayoutDto>>
{
    public async Task<Result<IReadOnlyList<CommissionPayoutDto>>> Handle(GetCommissionPayoutsQuery query, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();
        if (query.RecipientKind is { } rk) { conditions.Add("RecipientKind = @RecipientKind"); parameters.Add("RecipientKind", rk); }
        if (query.UserId is { } uid) { conditions.Add("UserId = @UserId"); parameters.Add("UserId", uid); }
        if (query.DriverId is { } did) { conditions.Add("DriverId = @DriverId"); parameters.Add("DriverId", did); }
        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<CommissionPayoutDto>(new CommandDefinition(
            "SELECT Id, RecipientKind, UserId, DriverId, MoneyAccountId, PaymentMethodId, Amount, PaidAt, ReferenceNo, Notes, CreatedBy, CreatedAt FROM fin.CommissionPayouts"
            + whereSql + " ORDER BY PaidAt DESC, Id DESC",
            parameters, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<CommissionPayoutDto>>.Success(rows);
    }
}

internal sealed class CreateCommissionPayoutHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateCommissionPayoutCommand, CommissionPayoutDto>
{
    public async Task<Result<CommissionPayoutDto>> Handle(CreateCommissionPayoutCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.CommissionLedgerIds is null || req.CommissionLedgerIds.Count == 0)
            return Result<CommissionPayoutDto>.Failure(FinanceData.Validation("لازم اختيار قيد عمولة واحد على الأقل."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;
        var ledgerIds = req.CommissionLedgerIds.Distinct().ToArray();

        var entries = (await connection.QueryAsync<(long Id, byte RecipientKind, int? UserId, int? DriverId, decimal CommissionAmount, byte EntryType)>(new CommandDefinition(
            "SELECT Id, RecipientKind, UserId, DriverId, CommissionAmount, EntryType FROM fin.CommissionLedger WHERE Id IN @Ids",
            new { Ids = ledgerIds }, transaction, cancellationToken: ct))).AsList();

        if (entries.Count != ledgerIds.Length)
            return Result<CommissionPayoutDto>.Failure(FinanceData.Validation("بعض قيود العمولات غير موجودة."));
        if (entries.Any(e => e.RecipientKind != req.RecipientKind || e.UserId != req.UserId || e.DriverId != req.DriverId || e.EntryType != 1))
            return Result<CommissionPayoutDto>.Failure(FinanceData.Validation("القيود لازم تطابق المستفيد وتكون قيود استحقاق."));

        var alreadyPaid = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.CommissionPayoutLines WHERE CommissionLedgerId IN @Ids",
            new { Ids = ledgerIds }, transaction, cancellationToken: ct));
        if (alreadyPaid > 0)
            return Result<CommissionPayoutDto>.Failure(FinanceData.Conflict("COMMISSION_ALREADY_PAID", "بعض العمولات تم صرفها مسبقًا."));

        var totalAmount = MoneyMath.Round(entries.Sum(e => e.CommissionAmount));
        if (totalAmount <= 0)
            return Result<CommissionPayoutDto>.Failure(FinanceData.Validation("إجمالي الصرف لازم يكون أكبر من صفر."));

        var now = clock.UtcNow;
        var payoutId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.CommissionPayouts
                (RecipientKind, UserId, DriverId, MoneyAccountId, PaymentMethodId, Amount, PaidAt, ReferenceNo, Notes, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@RecipientKind, @UserId, @DriverId, @MoneyAccountId, @PaymentMethodId, @Amount, @PaidAt, @ReferenceNo, @Notes, @CreatedBy)
            """,
            new
            {
                req.RecipientKind,
                req.UserId,
                req.DriverId,
                req.MoneyAccountId,
                req.PaymentMethodId,
                Amount = totalAmount,
                PaidAt = now,
                ReferenceNo = FinanceData.NormalizeOptional(req.ReferenceNo),
                Notes = FinanceData.NormalizeOptional(req.Notes),
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        foreach (var e in entries)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO fin.CommissionPayoutLines (PayoutId, CommissionLedgerId, Amount) VALUES (@PayoutId, @LedgerId, @Amount)",
                new { PayoutId = payoutId, LedgerId = e.Id, Amount = e.CommissionAmount },
                transaction, cancellationToken: ct));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.MoneyTransactions (MoneyAccountId, Amount, TransactionType, Description, OccurredAt, CreatedBy)
            VALUES (@MoneyAccountId, @NegAmount, 5, @Desc, @Now, @UserId)
            """,
            new
            {
                req.MoneyAccountId,
                NegAmount = -totalAmount,
                Desc = $"صرف عمولات (سند #{payoutId})",
                Now = now,
                UserId = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "CommissionPayout", payoutId.ToString(),
            $"صرف عمولات بمبلغ {totalAmount:0.00}", ct);

        var created = await connection.QuerySingleAsync<CommissionPayoutDto>(new CommandDefinition(
            "SELECT Id, RecipientKind, UserId, DriverId, MoneyAccountId, PaymentMethodId, Amount, PaidAt, ReferenceNo, Notes, CreatedBy, CreatedAt FROM fin.CommissionPayouts WHERE Id = @Id",
            new { Id = payoutId }, transaction, cancellationToken: ct));
        return Result<CommissionPayoutDto>.Success(created);
    }
}
