using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.Payments;

public sealed record GetPaymentMethodsQuery(bool? IsActive = null) : IQuery<IReadOnlyList<PaymentMethodDto>>;

public sealed record GetPaymentsQuery(
    int? Page,
    int? PageSize,
    int? InvoiceId,
    int? BookingId,
    int? ShiftId,
    byte? Status) : IQuery<PaymentPageDto>;

public sealed record CreatePaymentCommand(int ActorUserId, CreatePaymentRequest Request) : ICommand<PaymentDto>;

public sealed record RefundPaymentCommand(int ActorUserId, int PaymentId, RefundPaymentRequest Request) : ICommand<PaymentDto>;

internal static class PaymentData
{
    public static async Task<PaymentDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<PaymentDto>(new CommandDefinition(
            """
            SELECT p.Id, p.InvoiceId, p.BookingId, p.PaymentMethodId, pm.NameAr AS PaymentMethodNameAr,
                   p.Amount, p.PaidAt, p.ReferenceNo, p.MoneyAccountId, p.ShiftId, p.ReceivedBy, p.Status, p.Notes
            FROM fin.Payments p
            INNER JOIN fin.PaymentMethods pm ON pm.Id = p.PaymentMethodId
            WHERE p.Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));
}

internal sealed class GetPaymentMethodsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPaymentMethodsQuery, IReadOnlyList<PaymentMethodDto>>
{
    public async Task<Result<IReadOnlyList<PaymentMethodDto>>> Handle(GetPaymentMethodsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var whereSql = query.IsActive is { } isActive ? " WHERE IsActive = @IsActive" : string.Empty;
        var rows = (await connection.QueryAsync<PaymentMethodDto>(new CommandDefinition(
            "SELECT Id, RTRIM(Code) AS Code, NameAr, Kind, RequiresReference, IsActive FROM fin.PaymentMethods" + whereSql + " ORDER BY Id",
            new { query.IsActive }, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<PaymentMethodDto>>.Success(rows);
    }
}

internal sealed class GetPaymentsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPaymentsQuery, PaymentPageDto>
{
    public async Task<Result<PaymentPageDto>> Handle(GetPaymentsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FinanceData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.InvoiceId is { } invId) { conditions.Add("p.InvoiceId = @InvoiceId"); parameters.Add("InvoiceId", invId); }
        if (query.BookingId is { } bkId) { conditions.Add("p.BookingId = @BookingId"); parameters.Add("BookingId", bkId); }
        if (query.ShiftId is { } shId) { conditions.Add("p.ShiftId = @ShiftId"); parameters.Add("ShiftId", shId); }
        if (query.Status is { } st) { conditions.Add("p.Status = @Status"); parameters.Add("Status", st); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.Payments p" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<PaymentDto>(new CommandDefinition(
            $"""
             SELECT p.Id, p.InvoiceId, p.BookingId, p.PaymentMethodId, pm.NameAr AS PaymentMethodNameAr,
                    p.Amount, p.PaidAt, p.ReferenceNo, p.MoneyAccountId, p.ShiftId, p.ReceivedBy, p.Status, p.Notes
             FROM fin.Payments p
             INNER JOIN fin.PaymentMethods pm ON pm.Id = p.PaymentMethodId
             {whereSql}
             ORDER BY p.PaidAt DESC, p.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<PaymentPageDto>.Success(new PaymentPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class CreatePaymentHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreatePaymentCommand, PaymentDto>
{
    public async Task<Result<PaymentDto>> Handle(CreatePaymentCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.InvoiceId is null && req.BookingId is null)
            return Result<PaymentDto>.Failure(FinanceData.Validation("الدفعة لازم ترتبط بفاتورة أو بحجز."));
        if (req.Amount <= 0)
            return Result<PaymentDto>.Failure(FinanceData.Validation("مبلغ الدفعة لازم يكون أكبر من صفر."));

        var status = req.Status ?? (byte)2; // confirmed
        if (status is not (1 or 2))
            return Result<PaymentDto>.Failure(FinanceData.Validation("حالة الدفعة لازم تكون 1 (معلقة) أو 2 (مؤكدة)."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var pm = await connection.QuerySingleOrDefaultAsync<(int Id, bool RequiresReference, bool IsActive)>(new CommandDefinition(
            "SELECT Id, RequiresReference, IsActive FROM fin.PaymentMethods WHERE Id = @Id",
            new { Id = req.PaymentMethodId }, transaction, cancellationToken: ct));
        if (pm.Id == 0 || !pm.IsActive)
            return Result<PaymentDto>.Failure(FinanceData.Validation("وسيلة الدفع غير موجودة أو غير مفعلة."));

        var refNo = FinanceData.NormalizeOptional(req.ReferenceNo);
        if (pm.RequiresReference && string.IsNullOrEmpty(refNo))
            return Result<PaymentDto>.Failure(FinanceData.Validation("رقم المرجع مطلوب لوسيلة الدفع المختارة."));

        if (req.InvoiceId is { } invoiceId)
        {
            var invStatus = await connection.ExecuteScalarAsync<byte?>(new CommandDefinition(
                "SELECT Status FROM fin.Invoices WHERE Id = @Id",
                new { Id = invoiceId }, transaction, cancellationToken: ct));
            if (invStatus is null)
                return Result<PaymentDto>.Failure(FinanceData.NotFound("INVOICE_NOT_FOUND", "الفاتورة غير موجودة."));
            if (invStatus == 3)
                return Result<PaymentDto>.Failure(FinanceData.Validation("لا يمكن التحصيل على فاتورة ملغاة."));
        }

        if (req.BookingId is { } bookingId)
        {
            var bkExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM ops.Bookings WHERE Id = @Id",
                new { Id = bookingId }, transaction, cancellationToken: ct));
            if (bkExists == 0)
                return Result<PaymentDto>.Failure(FinanceData.NotFound("BOOKING_NOT_FOUND", "الحجز غير موجود."));
        }

        if (status == 2 && req.MoneyAccountId is null)
            return Result<PaymentDto>.Failure(FinanceData.Validation("الحساب المالي مطلوب للدفعة المؤكدة."));

        if (req.MoneyAccountId is { } accId)
        {
            var accActive = await connection.ExecuteScalarAsync<bool?>(new CommandDefinition(
                "SELECT IsActive FROM fin.MoneyAccounts WHERE Id = @Id",
                new { Id = accId }, transaction, cancellationToken: ct));
            if (accActive is not true)
                return Result<PaymentDto>.Failure(FinanceData.Validation("الحساب المالي غير موجود أو غير مفعل."));
        }

        if (req.ShiftId is { } shiftId)
        {
            var shiftClosed = await connection.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
                "SELECT ClosedAt FROM fin.CashierShifts WHERE Id = @Id",
                new { Id = shiftId }, transaction, cancellationToken: ct));
            var shiftExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM fin.CashierShifts WHERE Id = @Id",
                new { Id = shiftId }, transaction, cancellationToken: ct));
            if (shiftExists == 0)
                return Result<PaymentDto>.Failure(FinanceData.Validation("وردية الكاشير غير موجودة."));
            if (shiftClosed is not null)
                return Result<PaymentDto>.Failure(FinanceData.Validation("لا يمكن التحصيل على وردية مغلقة."));
        }

        var now = clock.UtcNow;
        var amount = MoneyMath.Round(req.Amount);

        var paymentId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.Payments
                (InvoiceId, BookingId, PaymentMethodId, Amount, PaidAt, ReferenceNo, MoneyAccountId, ShiftId, ReceivedBy, Status, Notes)
            OUTPUT INSERTED.Id
            VALUES
                (@InvoiceId, @BookingId, @PaymentMethodId, @Amount, @PaidAt, @ReferenceNo, @MoneyAccountId, @ShiftId, @ReceivedBy, @Status, @Notes)
            """,
            new
            {
                req.InvoiceId,
                req.BookingId,
                req.PaymentMethodId,
                Amount = amount,
                PaidAt = now,
                ReferenceNo = refNo,
                req.MoneyAccountId,
                req.ShiftId,
                ReceivedBy = command.ActorUserId,
                Status = status,
                Notes = FinanceData.NormalizeOptional(req.Notes)
            },
            transaction, cancellationToken: ct));

        if (status == 2 && req.MoneyAccountId is { } accountId)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO fin.MoneyTransactions
                    (MoneyAccountId, Amount, TransactionType, PaymentId, Description, OccurredAt, CreatedBy)
                VALUES
                    (@MoneyAccountId, @Amount, 1, @PaymentId, @Description, @OccurredAt, @CreatedBy)
                """,
                new
                {
                    MoneyAccountId = accountId,
                    Amount = amount,
                    PaymentId = paymentId,
                    Description = req.InvoiceId is { } inv ? $"تحصيل فاتورة #{inv}" : $"تحصيل عربون حجز #{req.BookingId}",
                    OccurredAt = now,
                    CreatedBy = command.ActorUserId
                },
                transaction, cancellationToken: ct));
        }

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "Payment", paymentId.ToString(),
            $"تحصيل دفعة #{paymentId} بمبلغ {amount:0.00}", ct);

        var created = await PaymentData.LoadAsync(connection, transaction, paymentId, ct)
            ?? throw new InvalidOperationException("The created payment could not be reloaded.");
        return Result<PaymentDto>.Success(created);
    }
}

internal sealed class RefundPaymentHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<RefundPaymentCommand, PaymentDto>
{
    public async Task<Result<PaymentDto>> Handle(RefundPaymentCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.Amount <= 0)
            return Result<PaymentDto>.Failure(FinanceData.Validation("مبلغ الاسترداد لازم يكون أكبر من صفر."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var original = await PaymentData.LoadAsync(connection, transaction, command.PaymentId, ct);
        if (original is null)
            return Result<PaymentDto>.Failure(FinanceData.NotFound("PAYMENT_NOT_FOUND", "الدفعة الأصلية غير موجودة."));
        if (original.Status != 2 || original.Amount <= 0)
            return Result<PaymentDto>.Failure(FinanceData.Validation("لا يمكن رد مبلغ إلا من دفعة مؤكدة موجبة."));
        if (req.Amount > original.Amount)
            return Result<PaymentDto>.Failure(FinanceData.Validation("مبلغ الاسترداد لا يتجاوز مبلغ الدفعة الأصلية."));

        var now = clock.UtcNow;
        var refundAmount = -MoneyMath.Round(req.Amount);

        var refundId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.Payments
                (InvoiceId, BookingId, PaymentMethodId, Amount, PaidAt, ReferenceNo, MoneyAccountId, ShiftId, ReceivedBy, Status, Notes)
            OUTPUT INSERTED.Id
            VALUES
                (@InvoiceId, @BookingId, @PaymentMethodId, @Amount, @PaidAt, @ReferenceNo, @MoneyAccountId, @ShiftId, @ReceivedBy, 2, @Notes)
            """,
            new
            {
                original.InvoiceId,
                original.BookingId,
                req.PaymentMethodId,
                Amount = refundAmount,
                PaidAt = now,
                ReferenceNo = FinanceData.NormalizeOptional(req.ReferenceNo),
                req.MoneyAccountId,
                req.ShiftId,
                ReceivedBy = command.ActorUserId,
                Notes = FinanceData.NormalizeOptional(req.Notes) ?? $"رد مبلغ للدفعة #{original.Id}"
            },
            transaction, cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.MoneyTransactions
                (MoneyAccountId, Amount, TransactionType, PaymentId, Description, OccurredAt, CreatedBy)
            VALUES
                (@MoneyAccountId, @Amount, 6, @PaymentId, @Description, @OccurredAt, @CreatedBy)
            """,
            new
            {
                req.MoneyAccountId,
                Amount = refundAmount,
                PaymentId = refundId,
                Description = $"استرداد دفعة #{original.Id}",
                OccurredAt = now,
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "Payment", refundId.ToString(),
            $"استرداد مبلغ {Math.Abs(refundAmount):0.00} للدفعة #{original.Id}", ct);

        var created = await PaymentData.LoadAsync(connection, transaction, refundId, ct)
            ?? throw new InvalidOperationException("The refund payment could not be reloaded.");
        return Result<PaymentDto>.Success(created);
    }
}
