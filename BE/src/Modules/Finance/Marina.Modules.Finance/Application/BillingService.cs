using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Finance.Domain;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application;

internal sealed class BillingService(
    IUnitOfWork unitOfWork,
    IDbConnectionFactory connectionFactory,
    IDocumentSequenceService sequences,
    IClock clock,
    IAuditLogWriter auditLog) : IBillingService
{
    public async Task<Result<IssuedInvoiceResultDto>> CreateAndIssueInvoiceAsync(
        int actorUserId,
        CreateInvoiceInternalRequest request,
        CancellationToken ct = default)
    {
        if (request.Lines.Count == 0)
            return Result<IssuedInvoiceResultDto>.Failure(FinanceData.Validation("الفاتورة لازم تحتوي على بند واحد على الأقل."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("CreateAndIssueInvoiceAsync requires an active transaction.");

        var (invoiceNo, _) = await sequences.NextAsync("INVOICE", ct);
        var now = clock.UtcNow;

        var calcs = request.Lines
            .Select(l => InvoiceCalculator.CalculateLine(l.Quantity, l.UnitPrice, l.DiscountAmount, l.VatPercent, l.PricesIncludeTax))
            .ToList();

        var netTotal = MoneyMath.Round(calcs.Sum(c => c.NetAmount));
        var discountTotal = MoneyMath.Round(calcs.Sum(c => c.DiscountAmount));
        var vatTotal = MoneyMath.Round(calcs.Sum(c => c.VatAmount));
        var grandTotal = MoneyMath.Round(calcs.Sum(c => c.LineTotal));

        var invoiceId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.Invoices
                (InvoiceNo, InvoiceType, OriginalInvoiceId, MooringContractId, DepartmentId, CustomerId,
                 IssuedAt, Status, NetTotal, DiscountTotal, VatTotal, GrandTotal, Notes, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@InvoiceNo, 1, NULL, @MooringContractId, @DepartmentId, @CustomerId,
                 @IssuedAt, 2, @NetTotal, @DiscountTotal, @VatTotal, @GrandTotal, @Notes, @CreatedBy)
            """,
            new
            {
                InvoiceNo = invoiceNo,
                request.MooringContractId,
                request.DepartmentId,
                request.CustomerId,
                IssuedAt = now,
                NetTotal = netTotal,
                DiscountTotal = discountTotal,
                VatTotal = vatTotal,
                GrandTotal = grandTotal,
                Notes = FinanceData.NormalizeOptional(request.Notes),
                CreatedBy = actorUserId
            },
            transaction,
            cancellationToken: ct));

        var issuedLines = new List<IssuedInvoiceLineDto>(request.Lines.Count);
        for (var i = 0; i < request.Lines.Count; i++)
        {
            var line = request.Lines[i];
            var calc = calcs[i];

            var lineId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                INSERT INTO fin.InvoiceLines
                    (InvoiceId, LineKind, SourceLineId, TicketId, RentalId, ServiceItemId, PriceListItemId,
                     DurationMinutes, PeriodFrom, PeriodTo, Description, Quantity, UnitPrice,
                     DiscountProgramId, DiscountAmount, NetAmount, TaxRateId, VatPercent, VatAmount, LineTotal)
                OUTPUT INSERTED.Id
                VALUES
                    (@InvoiceId, @LineKind, NULL, @TicketId, @RentalId, @ServiceItemId, @PriceListItemId,
                     @DurationMinutes, @PeriodFrom, @PeriodTo, @Description, @Quantity, @UnitPrice,
                     @DiscountProgramId, @DiscountAmount, @NetAmount, @TaxRateId, @VatPercent, @VatAmount, @LineTotal)
                """,
                new
                {
                    InvoiceId = invoiceId,
                    line.LineKind,
                    line.TicketId,
                    line.RentalId,
                    line.ServiceItemId,
                    line.PriceListItemId,
                    line.DurationMinutes,
                    PeriodFrom = line.PeriodFrom?.Date,
                    PeriodTo = line.PeriodTo?.Date,
                    Description = FinanceData.NormalizeOptional(line.Description),
                    line.Quantity,
                    UnitPrice = MoneyMath.Round(line.UnitPrice),
                    line.DiscountProgramId,
                    calc.DiscountAmount,
                    calc.NetAmount,
                    line.TaxRateId,
                    line.VatPercent,
                    calc.VatAmount,
                    calc.LineTotal
                },
                transaction,
                cancellationToken: ct));

            issuedLines.Add(new IssuedInvoiceLineDto(lineId, calc.NetAmount, calc.VatAmount, calc.LineTotal));
        }

        await auditLog.WriteAsync(actorUserId, AuditActions.Create, "Invoice", invoiceId.ToString(),
            $"إصدار فاتورة رقم {invoiceNo} بإجمالي {grandTotal:0.00}", ct);

        return Result<IssuedInvoiceResultDto>.Success(new IssuedInvoiceResultDto(
            invoiceId, invoiceNo, netTotal, discountTotal, vatTotal, grandTotal, issuedLines));
    }

    public async Task<Result<IssuedInvoiceLineDto>> AddLineToInvoiceAsync(
        int actorUserId,
        int invoiceId,
        CreateInvoiceLineInternalRequest line,
        CancellationToken ct = default)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("AddLineToInvoiceAsync requires an active transaction.");

        var status = await connection.ExecuteScalarAsync<byte?>(new CommandDefinition(
            "SELECT Status FROM fin.Invoices WHERE Id = @Id",
            new { Id = invoiceId }, transaction, cancellationToken: ct));
        if (status is null)
            return Result<IssuedInvoiceLineDto>.Failure(FinanceData.NotFound("INVOICE_NOT_FOUND", "الفاتورة غير موجودة."));
        if (status == 3)
            return Result<IssuedInvoiceLineDto>.Failure(FinanceData.Validation("لا يمكن إضافة بند لفاتورة ملغاة."));

        var calc = InvoiceCalculator.CalculateLine(line.Quantity, line.UnitPrice, line.DiscountAmount, line.VatPercent, line.PricesIncludeTax);

        var lineId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.InvoiceLines
                (InvoiceId, LineKind, SourceLineId, TicketId, RentalId, ServiceItemId, PriceListItemId,
                 DurationMinutes, PeriodFrom, PeriodTo, Description, Quantity, UnitPrice,
                 DiscountProgramId, DiscountAmount, NetAmount, TaxRateId, VatPercent, VatAmount, LineTotal)
            OUTPUT INSERTED.Id
            VALUES
                (@InvoiceId, @LineKind, NULL, @TicketId, @RentalId, @ServiceItemId, @PriceListItemId,
                 @DurationMinutes, @PeriodFrom, @PeriodTo, @Description, @Quantity, @UnitPrice,
                 @DiscountProgramId, @DiscountAmount, @NetAmount, @TaxRateId, @VatPercent, @VatAmount, @LineTotal)
            """,
            new
            {
                InvoiceId = invoiceId,
                line.LineKind,
                line.TicketId,
                line.RentalId,
                line.ServiceItemId,
                line.PriceListItemId,
                line.DurationMinutes,
                PeriodFrom = line.PeriodFrom?.Date,
                PeriodTo = line.PeriodTo?.Date,
                Description = FinanceData.NormalizeOptional(line.Description),
                line.Quantity,
                UnitPrice = MoneyMath.Round(line.UnitPrice),
                line.DiscountProgramId,
                calc.DiscountAmount,
                calc.NetAmount,
                line.TaxRateId,
                line.VatPercent,
                calc.VatAmount,
                calc.LineTotal
            },
            transaction,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE fin.Invoices
            SET NetTotal = NetTotal + @NetAmount,
                DiscountTotal = DiscountTotal + @DiscountAmount,
                VatTotal = VatTotal + @VatAmount,
                GrandTotal = GrandTotal + @LineTotal
            WHERE Id = @Id
            """,
            new { Id = invoiceId, calc.NetAmount, calc.DiscountAmount, calc.VatAmount, calc.LineTotal },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(actorUserId, AuditActions.Update, "Invoice", invoiceId.ToString(),
            $"إضافة بند للفاتورة #{invoiceId} بقيمة {calc.LineTotal:0.00}", ct);

        return Result<IssuedInvoiceLineDto>.Success(new IssuedInvoiceLineDto(lineId, calc.NetAmount, calc.VatAmount, calc.LineTotal));
    }

    public async Task<Result<bool>> ReverseTicketBillingAsync(
        int actorUserId,
        int ticketId,
        string reason,
        CancellationToken ct = default)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("ReverseTicketBillingAsync requires an active transaction.");

        var lineIds = (await connection.QueryAsync<int>(new CommandDefinition(
            "SELECT Id FROM fin.InvoiceLines WHERE TicketId = @TicketId",
            new { TicketId = ticketId }, transaction, cancellationToken: ct))).AsList();

        if (lineIds.Count == 0)
            return Result<bool>.Success(true);

        // Reverse commission ledger entries not yet reversed
        var commEntries = (await connection.QueryAsync<(long Id, int InvoiceLineId, byte RecipientKind, int? UserId, int? DriverId, int? RuleId, byte CalcMethod, decimal RuleValue, decimal BaseAmount, decimal CommissionAmount)>(new CommandDefinition(
            """
            SELECT c.Id, c.InvoiceLineId, c.RecipientKind, c.UserId, c.DriverId, c.RuleId, c.CalcMethod, c.RuleValue, c.BaseAmount, c.CommissionAmount
            FROM fin.CommissionLedger c
            WHERE c.InvoiceLineId IN @LineIds
              AND c.EntryType = 1
              AND NOT EXISTS (SELECT 1 FROM fin.CommissionLedger r WHERE r.ReversedEntryId = c.Id)
            """,
            new { LineIds = lineIds }, transaction, cancellationToken: ct))).AsList();

        foreach (var entry in commEntries)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO fin.CommissionLedger
                    (InvoiceLineId, RecipientKind, UserId, DriverId, RuleId, CalcMethod, RuleValue, BaseAmount, CommissionAmount, EntryType, ReversedEntryId)
                VALUES
                    (@InvoiceLineId, @RecipientKind, @UserId, @DriverId, @RuleId, @CalcMethod, @RuleValue, @BaseAmount, @CommissionAmount, 2, @ReversedEntryId)
                """,
                new
                {
                    entry.InvoiceLineId,
                    entry.RecipientKind,
                    entry.UserId,
                    entry.DriverId,
                    entry.RuleId,
                    entry.CalcMethod,
                    entry.RuleValue,
                    entry.BaseAmount,
                    entry.CommissionAmount,
                    ReversedEntryId = entry.Id
                },
                transaction, cancellationToken: ct));
        }

        // Reverse revenue share ledger entries not yet reversed
        var shareEntries = (await connection.QueryAsync<(long Id, int InvoiceLineId, int OwnerId, int? RuleId, decimal OwnershipPercent, decimal MarinaSharePercent, decimal BaseAmount, decimal ShareAmount)>(new CommandDefinition(
            """
            SELECT s.Id, s.InvoiceLineId, s.OwnerId, s.RuleId, s.OwnershipPercent, s.MarinaSharePercent, s.BaseAmount, s.ShareAmount
            FROM fin.RevenueShareLedger s
            WHERE s.InvoiceLineId IN @LineIds
              AND s.EntryType = 1
              AND NOT EXISTS (SELECT 1 FROM fin.RevenueShareLedger r WHERE r.ReversedEntryId = s.Id)
            """,
            new { LineIds = lineIds }, transaction, cancellationToken: ct))).AsList();

        foreach (var entry in shareEntries)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO fin.RevenueShareLedger
                    (InvoiceLineId, OwnerId, RuleId, OwnershipPercent, MarinaSharePercent, BaseAmount, ShareAmount, EntryType, ReversedEntryId)
                VALUES
                    (@InvoiceLineId, @OwnerId, @RuleId, @OwnershipPercent, @MarinaSharePercent, @BaseAmount, @ShareAmount, 2, @ReversedEntryId)
                """,
                new
                {
                    entry.InvoiceLineId,
                    entry.OwnerId,
                    entry.RuleId,
                    entry.OwnershipPercent,
                    entry.MarinaSharePercent,
                    entry.BaseAmount,
                    entry.ShareAmount,
                    ReversedEntryId = entry.Id
                },
                transaction, cancellationToken: ct));
        }

        // Find distinct invoices for these lines; if unpaid -> void, else create credit note
        var invoiceIds = (await connection.QueryAsync<int>(new CommandDefinition(
            "SELECT DISTINCT InvoiceId FROM fin.InvoiceLines WHERE Id IN @LineIds",
            new { LineIds = lineIds }, transaction, cancellationToken: ct))).AsList();

        foreach (var invoiceId in invoiceIds)
        {
            var paidTotal = await connection.ExecuteScalarAsync<decimal>(new CommandDefinition(
                "SELECT ISNULL(SUM(Amount), 0) FROM fin.Payments WHERE InvoiceId = @InvoiceId AND Status = 2",
                new { InvoiceId = invoiceId }, transaction, cancellationToken: ct));

            if (paidTotal == 0m)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE fin.Invoices SET Status = 3, Notes = CONCAT(ISNULL(Notes, ''), N' | إلغاء: ', @Reason) WHERE Id = @Id AND Status <> 3",
                    new { Id = invoiceId, Reason = reason }, transaction, cancellationToken: ct));
            }
            else
            {
                var (creditNo, _) = await sequences.NextAsync("CREDIT_NOTE", ct);
                var inv = await connection.QuerySingleAsync<(int DepartmentId, int? CustomerId, decimal NetTotal, decimal DiscountTotal, decimal VatTotal, decimal GrandTotal)>(
                    new CommandDefinition(
                        "SELECT DepartmentId, CustomerId, NetTotal, DiscountTotal, VatTotal, GrandTotal FROM fin.Invoices WHERE Id = @Id",
                        new { Id = invoiceId }, transaction, cancellationToken: ct));

                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO fin.Invoices
                        (InvoiceNo, InvoiceType, OriginalInvoiceId, MooringContractId, DepartmentId, CustomerId,
                         IssuedAt, Status, NetTotal, DiscountTotal, VatTotal, GrandTotal, Notes, CreatedBy)
                    VALUES
                        (@InvoiceNo, 2, @OriginalInvoiceId, NULL, @DepartmentId, @CustomerId,
                         @IssuedAt, 2, @NetTotal, @DiscountTotal, @VatTotal, @GrandTotal, @Notes, @CreatedBy)
                    """,
                    new
                    {
                        InvoiceNo = creditNo,
                        OriginalInvoiceId = invoiceId,
                        inv.DepartmentId,
                        inv.CustomerId,
                        IssuedAt = clock.UtcNow,
                        NetTotal = -inv.NetTotal,
                        DiscountTotal = -inv.DiscountTotal,
                        VatTotal = -inv.VatTotal,
                        GrandTotal = -inv.GrandTotal,
                        Notes = $"إشعار دائن لإلغاء تذكرة #{ticketId}: {reason}",
                        CreatedBy = actorUserId
                    },
                    transaction, cancellationToken: ct));
            }
        }

        return Result<bool>.Success(true);
    }

    public async Task LinkTicketToLinesAsync(int ticketId, IReadOnlyList<int> lineIds, CancellationToken ct = default)
    {
        if (lineIds.Count == 0) return;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("LinkTicketToLinesAsync requires an active transaction.");

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE fin.InvoiceLines SET TicketId = @TicketId WHERE Id IN @LineIds",
            new { TicketId = ticketId, LineIds = lineIds },
            transaction, cancellationToken: ct));
    }

    public async Task RecordCommissionAsync(RecordCommissionInternalRequest request, CancellationToken ct = default)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("RecordCommissionAsync requires an active transaction.");

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.CommissionLedger
                (InvoiceLineId, RecipientKind, UserId, DriverId, RuleId, CalcMethod, RuleValue, BaseAmount, CommissionAmount, EntryType)
            VALUES
                (@InvoiceLineId, @RecipientKind, @UserId, @DriverId, @RuleId, @CalcMethod, @RuleValue, @BaseAmount, @CommissionAmount, 1)
            """,
            new
            {
                request.InvoiceLineId,
                request.RecipientKind,
                request.UserId,
                request.DriverId,
                request.RuleId,
                request.CalcMethod,
                RuleValue = MoneyMath.Round(request.RuleValue),
                BaseAmount = MoneyMath.Round(request.BaseAmount),
                CommissionAmount = MoneyMath.Round(request.CommissionAmount)
            },
            transaction, cancellationToken: ct));
    }

    public async Task RecordRevenueShareAsync(RecordRevenueShareInternalRequest request, CancellationToken ct = default)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("RecordRevenueShareAsync requires an active transaction.");

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.RevenueShareLedger
                (InvoiceLineId, OwnerId, RuleId, OwnershipPercent, MarinaSharePercent, BaseAmount, ShareAmount, EntryType)
            VALUES
                (@InvoiceLineId, @OwnerId, @RuleId, @OwnershipPercent, @MarinaSharePercent, @BaseAmount, @ShareAmount, 1)
            """,
            new
            {
                request.InvoiceLineId,
                request.OwnerId,
                request.RuleId,
                request.OwnershipPercent,
                request.MarinaSharePercent,
                BaseAmount = MoneyMath.Round(request.BaseAmount),
                ShareAmount = MoneyMath.Round(request.ShareAmount)
            },
            transaction, cancellationToken: ct));
    }

    public async Task<bool> BookingHasConfirmedPaymentAsync(int bookingId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.Payments WHERE BookingId = @BookingId AND Status = 2 AND Amount > 0",
            new { BookingId = bookingId }, cancellationToken: ct));
        return count > 0;
    }
}
