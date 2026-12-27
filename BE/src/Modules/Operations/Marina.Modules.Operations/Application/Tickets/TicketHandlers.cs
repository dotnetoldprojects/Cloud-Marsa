using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Operations.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Operations.Application.Tickets;

public sealed record GetTicketsQuery(
    int? Page,
    int? PageSize,
    int? AssetId,
    int? CustomerId,
    byte? Status) : IQuery<TicketPageDto>;

public sealed record GetTicketByIdQuery(int Id) : IQuery<TicketDto>;

public sealed record CreateTicketCommand(int ActorUserId, CreateTicketRequest Request) : ICommand<TicketDto>;

public sealed record StartTicketCommand(int ActorUserId, int TicketId) : ICommand<TicketDto>;

public sealed record CompleteTicketCommand(int ActorUserId, int TicketId, CompleteTicketRequest Request) : ICommand<TicketDto>;

public sealed record CancelTicketCommand(int ActorUserId, int TicketId, CancelTicketRequest Request) : ICommand<TicketDto>;

internal sealed class TicketRow
{
    public int Id { get; set; }
    public int TicketNo { get; set; }
    public int? BookingId { get; set; }
    public int InvoiceLineId { get; set; }
    public int InvoiceId { get; set; }
    public int InvoiceNo { get; set; }
    public decimal InvoiceGrandTotal { get; set; }
    public int AssetId { get; set; }
    public int? DriverId { get; set; }
    public int? CustomerId { get; set; }
    public int? DurationId { get; set; }
    public int PlannedMinutes { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime PlannedEndAt { get; set; }
    public DateTime? ActualEndAt { get; set; }
    public byte Status { get; set; }
    public DateTime? CancelledAt { get; set; }
    public int? CancelledBy { get; set; }
    public string? CancelReason { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CreatedBy { get; set; }
}

internal static class TicketData
{
    public static async Task<TicketDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<TicketRow>(new CommandDefinition(
            """
            SELECT t.Id, t.TicketNo, t.BookingId, t.InvoiceLineId,
                   il.InvoiceId, i.InvoiceNo, i.GrandTotal AS InvoiceGrandTotal,
                   t.AssetId, t.DriverId, t.CustomerId, t.DurationId, t.PlannedMinutes,
                   t.StartAt, t.PlannedEndAt, t.ActualEndAt, t.Status,
                   t.CancelledAt, t.CancelledBy, t.CancelReason, t.Notes, t.CreatedAt, t.CreatedBy
            FROM ops.Tickets t
            INNER JOIN fin.InvoiceLines il ON il.Id = t.InvoiceLineId
            INNER JOIN fin.Invoices i ON i.Id = il.InvoiceId
            WHERE t.Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));

        if (row is null) return null;

        var companions = (await connection.QueryAsync<TicketCompanionDto>(new CommandDefinition(
            "SELECT Id, TicketId, CustomerId, InvoiceLineId, CreatedAt FROM ops.TicketCompanions WHERE TicketId = @TicketId ORDER BY Id",
            new { TicketId = id }, transaction, cancellationToken: ct))).AsList();

        return Map(row, companions);
    }

    public static TicketDto Map(TicketRow r, IReadOnlyList<TicketCompanionDto> companions) =>
        new(r.Id, r.TicketNo, r.BookingId, r.InvoiceLineId, r.InvoiceId, r.InvoiceNo, r.InvoiceGrandTotal,
            r.AssetId, r.DriverId, r.CustomerId, r.DurationId, r.PlannedMinutes,
            r.StartAt, r.PlannedEndAt, r.ActualEndAt, r.Status,
            r.CancelledAt, r.CancelledBy, r.CancelReason, r.Notes, r.CreatedAt, r.CreatedBy, companions);
}

internal sealed class GetTicketsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetTicketsQuery, TicketPageDto>
{
    public async Task<Result<TicketPageDto>> Handle(GetTicketsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = OperationsData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AssetId is { } assetId) { conditions.Add("t.AssetId = @AssetId"); parameters.Add("AssetId", assetId); }
        if (query.CustomerId is { } customerId) { conditions.Add("t.CustomerId = @CustomerId"); parameters.Add("CustomerId", customerId); }
        if (query.Status is { } status) { conditions.Add("t.Status = @Status"); parameters.Add("Status", status); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Tickets t" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<TicketRow>(new CommandDefinition(
            $"""
             SELECT t.Id, t.TicketNo, t.BookingId, t.InvoiceLineId,
                    il.InvoiceId, i.InvoiceNo, i.GrandTotal AS InvoiceGrandTotal,
                    t.AssetId, t.DriverId, t.CustomerId, t.DurationId, t.PlannedMinutes,
                    t.StartAt, t.PlannedEndAt, t.ActualEndAt, t.Status,
                    t.CancelledAt, t.CancelledBy, t.CancelReason, t.Notes, t.CreatedAt, t.CreatedBy
             FROM ops.Tickets t
             INNER JOIN fin.InvoiceLines il ON il.Id = t.InvoiceLineId
             INNER JOIN fin.Invoices i ON i.Id = il.InvoiceId
             {whereSql}
             ORDER BY t.StartAt DESC, t.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        var items = rows.Select(r => TicketData.Map(r, [])).ToList();
        return Result<TicketPageDto>.Success(new TicketPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetTicketByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetTicketByIdQuery, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(GetTicketByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var dto = await TicketData.LoadAsync(connection, null, query.Id, ct);
        return dto is null
            ? Result<TicketDto>.Failure(OperationsData.NotFound("TICKET_NOT_FOUND", "التذكرة غير موجودة."))
            : Result<TicketDto>.Success(dto);
    }
}

internal sealed class CreateTicketHandler(
    IUnitOfWork unitOfWork,
    IDocumentSequenceService sequences,
    IFleetDirectory fleetDirectory,
    ICrmDirectory crmDirectory,
    IPlatformDirectory platformDirectory,
    IPriceResolver priceResolver,
    IBillingService billingService,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateTicketCommand, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(CreateTicketCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var asset = await fleetDirectory.FindAssetAsync(req.AssetId, ct);
        if (asset is null)
            return Result<TicketDto>.Failure(OperationsData.Validation("الأصل غير موجود."));
        if (!asset.IsOperated || asset.Status != 1)
            return Result<TicketDto>.Failure(OperationsData.Validation("الأصل غير متاح للتشغيل حاليًا."));

        if (asset.RequiresDriver && req.DriverId is null)
            return Result<TicketDto>.Failure(OperationsData.Validation("هذا الأصل يتطلب اختيار سائق."));

        if (req.DriverId is { } driverId)
        {
            var driver = await fleetDirectory.FindDriverAsync(driverId, ct);
            if (driver is null || !driver.IsActive)
                return Result<TicketDto>.Failure(OperationsData.Validation("السائق غير موجود أو غير نشط."));
        }

        if (req.CustomerId is { } custId && await crmDirectory.FindCustomerAsync(custId, ct) is null)
            return Result<TicketDto>.Failure(OperationsData.Validation("العميل غير موجود."));

        var duration = await priceResolver.FindDurationAsync(req.DurationId, ct);
        if (duration is null || !duration.IsActive)
            return Result<TicketDto>.Failure(OperationsData.Validation("المدة غير موجودة أو غير مفعلة."));

        var startAt = req.StartAt ?? clock.UtcNow;
        var plannedEndAt = startAt.AddMinutes(duration.Minutes);
        var onDate = DateOnly.FromDateTime(startAt);

        var resolvedPrice = await priceResolver.ResolveAssetPriceAsync(asset.Id, asset.AssetTypeId, duration.Id, onDate, ct);
        if (resolvedPrice is null)
            return Result<TicketDto>.Failure(OperationsData.Validation("لا يوجد سعر محدد لهذا الأصل وهذه المدة."));

        var companions = req.CompanionCustomerIds ?? [];
        if (companions.Count > 0 && !asset.AllowsCompanions)
            return Result<TicketDto>.Failure(OperationsData.Validation("هذا الأصل لا يسمح بإضافة مرافقين."));

        foreach (var compId in companions)
        {
            if (await crmDirectory.FindCustomerAsync(compId, ct) is null)
                return Result<TicketDto>.Failure(OperationsData.Validation($"العميل المرافق #{compId} غير موجود."));
        }

        // Discount
        decimal discountAmount = 0m;
        if (req.DiscountProgramId is { } dpId)
        {
            var dp = await priceResolver.FindDiscountProgramAsync(dpId, ct);
            if (dp is null || !dp.IsActive)
                return Result<TicketDto>.Failure(OperationsData.Validation("برنامج الخصم غير موجود أو غير مفعل."));
            discountAmount = dp.Method == 1
                ? MoneyMath.Round(resolvedPrice.Amount * (dp.Value / 100m))
                : MoneyMath.Round(dp.Value);
        }

        // Tax & tenant settings
        var taxRates = (await platformDirectory.GetTaxRatesAsync(ct)).ToDictionary(t => t.Id);
        decimal vatPercent = 0m;
        if (req.TaxRateId is { } trId)
        {
            if (!taxRates.TryGetValue(trId, out var tr))
                return Result<TicketDto>.Failure(OperationsData.Validation("فئة الضريبة غير موجودة."));
            vatPercent = tr.RatePercent;
        }
        var settings = await platformDirectory.GetTenantSettingsAsync(ct);
        var pricesIncludeTax = settings?.PricesIncludeTax ?? false;

        // Lock asset row and check overlap + open maintenance
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT Id FROM ops.Assets WITH (UPDLOCK, HOLDLOCK) WHERE Id = @AssetId",
            new { req.AssetId }, transaction, cancellationToken: ct));

        var openMaint = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.MaintenanceRecords WHERE AssetId = @AssetId AND CompletedOn IS NULL",
            new { req.AssetId }, transaction, cancellationToken: ct));
        if (openMaint > 0)
            return Result<TicketDto>.Failure(OperationsData.Conflict("ASSET_UNDER_MAINTENANCE", "الأصل في الصيانة حاليًا."));

        var overlapping = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            SELECT COUNT(1)
            FROM ops.Tickets
            WHERE AssetId = @AssetId
              AND Status IN (1, 2)
              AND StartAt < @PlannedEndAt
              AND PlannedEndAt > @StartAt
            """,
            new { req.AssetId, StartAt = startAt, PlannedEndAt = plannedEndAt },
            transaction, cancellationToken: ct));
        if (overlapping > 0)
            return Result<TicketDto>.Failure(OperationsData.Conflict("ASSET_TIME_CONFLICT", "الأصل محجوز بتذكرة أخرى في نفس الوقت."));

        // Build invoice lines
        var lines = new List<CreateInvoiceLineInternalRequest>
        {
            new(1, null, null, null, resolvedPrice.PriceListItemId, duration.Minutes,
                null, null, $"رحلة {asset.Name} - {duration.NameAr}",
                1m, resolvedPrice.Amount, req.DiscountProgramId, discountAmount, req.TaxRateId, vatPercent, pricesIncludeTax)
        };

        if (req.ServiceLines is not null)
        {
            foreach (var sl in req.ServiceLines)
            {
                if (sl.Quantity <= 0)
                    return Result<TicketDto>.Failure(OperationsData.Validation("كمية الخدمة الإضافية لازم تكون أكبر من صفر."));
                var svcPrice = await priceResolver.ResolveServiceItemPriceAsync(sl.ServiceItemId, duration.Id, onDate, ct);
                if (svcPrice is null)
                    return Result<TicketDto>.Failure(OperationsData.Validation($"لا يوجد سعر للخدمة #{sl.ServiceItemId}."));

                lines.Add(new CreateInvoiceLineInternalRequest(
                    4, null, null, sl.ServiceItemId, null, duration.Minutes,
                    null, null, $"خدمة إضافية #{sl.ServiceItemId}",
                    sl.Quantity, svcPrice.Value, sl.DiscountProgramId, 0m, req.TaxRateId, vatPercent, pricesIncludeTax));
            }
        }

        var invoiceResult = await billingService.CreateAndIssueInvoiceAsync(
            command.ActorUserId,
            new CreateInvoiceInternalRequest(asset.DepartmentId, req.CustomerId, null, req.Notes, lines),
            ct);
        if (invoiceResult.IsFailure)
            return Result<TicketDto>.Failure(invoiceResult.Error);

        var mainLine = invoiceResult.Value.Lines[0];
        var (ticketNo, _) = await sequences.NextAsync("TICKET", ct);

        var ticketId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.Tickets
                (TicketNo, BookingId, InvoiceLineId, AssetId, DriverId, CustomerId, DurationId,
                 PlannedMinutes, StartAt, PlannedEndAt, Status, Notes, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@TicketNo, @BookingId, @InvoiceLineId, @AssetId, @DriverId, @CustomerId, @DurationId,
                 @PlannedMinutes, @StartAt, @PlannedEndAt, 1, @Notes, @CreatedBy)
            """,
            new
            {
                TicketNo = ticketNo,
                req.BookingId,
                InvoiceLineId = mainLine.Id,
                req.AssetId,
                req.DriverId,
                req.CustomerId,
                req.DurationId,
                PlannedMinutes = duration.Minutes,
                StartAt = startAt,
                PlannedEndAt = plannedEndAt,
                Notes = OperationsData.NormalizeOptional(req.Notes),
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await billingService.LinkTicketToLinesAsync(ticketId, invoiceResult.Value.Lines.Select(l => l.Id).ToList(), ct);

        foreach (var compCustomerId in companions)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO ops.TicketCompanions (TicketId, CustomerId, InvoiceLineId, CreatedBy) VALUES (@TicketId, @CustomerId, NULL, @CreatedBy)",
                new { TicketId = ticketId, CustomerId = compCustomerId, CreatedBy = command.ActorUserId },
                transaction, cancellationToken: ct));
        }

        // Commissions (driver & internal cashier)
        if (req.DriverId is { } dId)
        {
            var driverRule = await priceResolver.ResolveCommissionRuleAsync(3, asset.Id, asset.AssetTypeId, duration.Id, onDate, ct);
            if (driverRule is not null)
            {
                var commAmount = driverRule.CalcMethod == 1
                    ? MoneyMath.Round(mainLine.NetAmount * (driverRule.Value / 100m))
                    : MoneyMath.Round(driverRule.Value);
                if (commAmount > 0)
                {
                    await billingService.RecordCommissionAsync(new RecordCommissionInternalRequest(
                        mainLine.Id, 3, null, dId, null, driverRule.CalcMethod, driverRule.Value, mainLine.NetAmount, commAmount), ct);
                }
            }
        }

        var cashierRule = await priceResolver.ResolveCommissionRuleAsync(1, asset.Id, asset.AssetTypeId, duration.Id, onDate, ct);
        if (cashierRule is not null)
        {
            var commAmount = cashierRule.CalcMethod == 1
                ? MoneyMath.Round(mainLine.NetAmount * (cashierRule.Value / 100m))
                : MoneyMath.Round(cashierRule.Value);
            if (commAmount > 0)
            {
                await billingService.RecordCommissionAsync(new RecordCommissionInternalRequest(
                    mainLine.Id, 1, command.ActorUserId, null, null, cashierRule.CalcMethod, cashierRule.Value, mainLine.NetAmount, commAmount), ct);
            }
        }

        // Revenue shares for asset owners
        var marinaSharePercent = await priceResolver.ResolveRevenueSharePercentAsync(asset.Id, asset.AssetTypeId, onDate, ct);
        if (marinaSharePercent is { } mShare)
        {
            var ownerTotalSharePercent = 100m - mShare;
            if (ownerTotalSharePercent > 0)
            {
                var ownerships = await fleetDirectory.GetActiveOwnershipsAsync(asset.Id, ct);
                foreach (var own in ownerships)
                {
                    var shareAmount = MoneyMath.Round(mainLine.NetAmount * (ownerTotalSharePercent / 100m) * (own.SharePercent / 100m));
                    if (shareAmount > 0)
                    {
                        await billingService.RecordRevenueShareAsync(new RecordRevenueShareInternalRequest(
                            mainLine.Id, own.OwnerId, null, own.SharePercent, mShare, mainLine.NetAmount, shareAmount), ct);
                    }
                }
            }
        }

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "Ticket", ticketId.ToString(),
            $"إصدار تذكرة رقم {ticketNo} للأصل {asset.Name}", ct);

        var created = await TicketData.LoadAsync(connection, transaction, ticketId, ct)
            ?? throw new InvalidOperationException("The created ticket could not be reloaded.");
        return Result<TicketDto>.Success(created);
    }
}

internal sealed class StartTicketHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog)
    : ICommandHandler<StartTicketCommand, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(StartTicketCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await TicketData.LoadAsync(connection, transaction, command.TicketId, ct);
        if (existing is null)
            return Result<TicketDto>.Failure(OperationsData.NotFound("TICKET_NOT_FOUND", "التذكرة غير موجودة."));
        if (existing.Status != 1)
            return Result<TicketDto>.Failure(OperationsData.Conflict("INVALID_TICKET_STATUS", "لا يمكن بدء رحلة إلا لتذكرة في حالة مصدرة."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.Tickets SET Status = 2 WHERE Id = @Id",
            new { Id = command.TicketId }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "Ticket", command.TicketId.ToString(),
            $"بدء رحلة تذكرة #{existing.TicketNo}", ct);

        var updated = await TicketData.LoadAsync(connection, transaction, command.TicketId, ct)
            ?? throw new InvalidOperationException("The started ticket could not be reloaded.");
        return Result<TicketDto>.Success(updated);
    }
}

internal sealed class CompleteTicketHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IPlatformDirectory platformDirectory,
    IPriceResolver priceResolver,
    IBillingService billingService,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CompleteTicketCommand, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(CompleteTicketCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await TicketData.LoadAsync(connection, transaction, command.TicketId, ct);
        if (existing is null)
            return Result<TicketDto>.Failure(OperationsData.NotFound("TICKET_NOT_FOUND", "التذكرة غير موجودة."));
        if (existing.Status is not (1 or 2))
            return Result<TicketDto>.Failure(OperationsData.Conflict("INVALID_TICKET_STATUS", "لا يمكن إنهاء تذكرة منتهية أو ملغاة."));

        var actualEndAt = command.Request.ActualEndAt ?? clock.UtcNow;
        if (actualEndAt < existing.StartAt)
            return Result<TicketDto>.Failure(OperationsData.Validation("وقت الانتهاء الفعلي لا يسبق وقت البداية."));

        if (actualEndAt > existing.PlannedEndAt && existing.DurationId is { } durId)
        {
            var overtimeMinutes = (int)Math.Ceiling((actualEndAt - existing.PlannedEndAt).TotalMinutes);
            var asset = await fleetDirectory.FindAssetAsync(existing.AssetId, ct);
            if (asset is not null && overtimeMinutes > 0)
            {
                var price = await priceResolver.ResolveAssetPriceAsync(asset.Id, asset.AssetTypeId, durId, DateOnly.FromDateTime(existing.StartAt), ct);
                if (price?.OvertimeRatePerMinute is { } rate && rate > 0)
                {
                    decimal vatPercent = 0m;
                    if (command.Request.TaxRateId is { } trId)
                    {
                        var tr = (await platformDirectory.GetTaxRatesAsync(ct)).FirstOrDefault(t => t.Id == trId);
                        if (tr is not null) vatPercent = tr.RatePercent;
                    }
                    var settings = await platformDirectory.GetTenantSettingsAsync(ct);

                    await billingService.AddLineToInvoiceAsync(
                        command.ActorUserId,
                        existing.InvoiceId,
                        new CreateInvoiceLineInternalRequest(
                            5, existing.Id, null, null, price.PriceListItemId, overtimeMinutes,
                            null, null, $"وقت إضافي ({overtimeMinutes} دقيقة) للتذكرة #{existing.TicketNo}",
                            overtimeMinutes, rate, null, 0m, command.Request.TaxRateId, vatPercent,
                            settings?.PricesIncludeTax ?? false),
                        ct);
                }
            }
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.Tickets SET Status = 3, ActualEndAt = @ActualEndAt WHERE Id = @Id",
            new { Id = command.TicketId, ActualEndAt = actualEndAt }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "Ticket", command.TicketId.ToString(),
            $"إنهاء تذكرة #{existing.TicketNo}", ct);

        var updated = await TicketData.LoadAsync(connection, transaction, command.TicketId, ct)
            ?? throw new InvalidOperationException("The completed ticket could not be reloaded.");
        return Result<TicketDto>.Success(updated);
    }
}

internal sealed class CancelTicketHandler(
    IUnitOfWork unitOfWork,
    IBillingService billingService,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CancelTicketCommand, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(CancelTicketCommand command, CancellationToken ct)
    {
        var reason = OperationsData.NormalizeOptional(command.Request.Reason);
        if (string.IsNullOrEmpty(reason))
            return Result<TicketDto>.Failure(OperationsData.Validation("سبب الإلغاء مطلوب."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await TicketData.LoadAsync(connection, transaction, command.TicketId, ct);
        if (existing is null)
            return Result<TicketDto>.Failure(OperationsData.NotFound("TICKET_NOT_FOUND", "التذكرة غير موجودة."));
        if (existing.Status is 3 or 4)
            return Result<TicketDto>.Failure(OperationsData.Conflict("INVALID_TICKET_STATUS", "التذكرة منتهية أو ملغاة بالفعل."));

        var reverseResult = await billingService.ReverseTicketBillingAsync(command.ActorUserId, command.TicketId, reason, ct);
        if (reverseResult.IsFailure)
            return Result<TicketDto>.Failure(reverseResult.Error);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE ops.Tickets
            SET Status = 4,
                CancelledAt = @CancelledAt,
                CancelledBy = @CancelledBy,
                CancelReason = @Reason
            WHERE Id = @Id
            """,
            new { Id = command.TicketId, CancelledAt = clock.UtcNow, CancelledBy = command.ActorUserId, Reason = reason },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Cancel, "Ticket", command.TicketId.ToString(),
            $"إلغاء تذكرة #{existing.TicketNo}: {reason}", ct);

        var updated = await TicketData.LoadAsync(connection, transaction, command.TicketId, ct)
            ?? throw new InvalidOperationException("The cancelled ticket could not be reloaded.");
        return Result<TicketDto>.Success(updated);
    }
}
