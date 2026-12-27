using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.Invoices;

public sealed record GetInvoicesQuery(
    int? Page,
    int? PageSize,
    int? DepartmentId,
    int? CustomerId,
    byte? Status,
    byte? InvoiceType) : IQuery<InvoicePageDto>;

public sealed record GetInvoiceByIdQuery(int Id) : IQuery<InvoiceDto>;

public sealed record CreateInvoiceCommand(int ActorUserId, CreateInvoiceRequest Request) : ICommand<InvoiceDto>;

public sealed record VoidInvoiceCommand(int ActorUserId, int Id, VoidInvoiceRequest Request) : ICommand<InvoiceDto>;

internal sealed class InvoiceRow
{
    public int Id { get; set; }
    public int InvoiceNo { get; set; }
    public byte InvoiceType { get; set; }
    public int? OriginalInvoiceId { get; set; }
    public int? MooringContractId { get; set; }
    public int DepartmentId { get; set; }
    public int? CustomerId { get; set; }
    public DateTime IssuedAt { get; set; }
    public byte Status { get; set; }
    public decimal NetTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal VatTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidTotal { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CreatedBy { get; set; }
}

internal static class InvoiceData
{
    public static async Task<InvoiceDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<InvoiceRow>(new CommandDefinition(
            """
            SELECT i.Id, i.InvoiceNo, i.InvoiceType, i.OriginalInvoiceId, i.MooringContractId, i.DepartmentId,
                   i.CustomerId, i.IssuedAt, i.Status, i.NetTotal, i.DiscountTotal, i.VatTotal, i.GrandTotal,
                   ISNULL((SELECT SUM(p.Amount) FROM fin.Payments p WHERE p.InvoiceId = i.Id AND p.Status = 2), 0) AS PaidTotal,
                   i.Notes, i.CreatedAt, i.CreatedBy
            FROM fin.Invoices i
            WHERE i.Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));

        if (row is null) return null;

        var lines = (await connection.QueryAsync<InvoiceLineDto>(new CommandDefinition(
            """
            SELECT Id, InvoiceId, LineKind, TicketId, RentalId, ServiceItemId, PriceListItemId,
                   DurationMinutes, Description, Quantity, UnitPrice, DiscountProgramId, DiscountAmount,
                   NetAmount, TaxRateId, VatPercent, VatAmount, LineTotal
            FROM fin.InvoiceLines
            WHERE InvoiceId = @InvoiceId
            ORDER BY Id
            """,
            new { InvoiceId = id }, transaction, cancellationToken: ct))).AsList();

        return new InvoiceDto(
            row.Id, row.InvoiceNo, row.InvoiceType, row.OriginalInvoiceId, row.MooringContractId,
            row.DepartmentId, row.CustomerId, row.IssuedAt, row.Status,
            row.NetTotal, row.DiscountTotal, row.VatTotal, row.GrandTotal,
            row.PaidTotal, MoneyMath.Round(row.GrandTotal - row.PaidTotal),
            row.Notes, row.CreatedAt, row.CreatedBy, lines);
    }
}

internal sealed class GetInvoicesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetInvoicesQuery, InvoicePageDto>
{
    public async Task<Result<InvoicePageDto>> Handle(GetInvoicesQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FinanceData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.DepartmentId is { } deptId)
        {
            conditions.Add("i.DepartmentId = @DepartmentId");
            parameters.Add("DepartmentId", deptId);
        }
        if (query.CustomerId is { } custId)
        {
            conditions.Add("i.CustomerId = @CustomerId");
            parameters.Add("CustomerId", custId);
        }
        if (query.Status is { } status)
        {
            conditions.Add("i.Status = @Status");
            parameters.Add("Status", status);
        }
        if (query.InvoiceType is { } invType)
        {
            conditions.Add("i.InvoiceType = @InvoiceType");
            parameters.Add("InvoiceType", invType);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.Invoices i" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<InvoiceRow>(new CommandDefinition(
            $"""
             SELECT i.Id, i.InvoiceNo, i.InvoiceType, i.OriginalInvoiceId, i.MooringContractId, i.DepartmentId,
                    i.CustomerId, i.IssuedAt, i.Status, i.NetTotal, i.DiscountTotal, i.VatTotal, i.GrandTotal,
                    ISNULL((SELECT SUM(p.Amount) FROM fin.Payments p WHERE p.InvoiceId = i.Id AND p.Status = 2), 0) AS PaidTotal,
                    i.Notes, i.CreatedAt, i.CreatedBy
             FROM fin.Invoices i
             {whereSql}
             ORDER BY i.IssuedAt DESC, i.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        var items = rows.Select(r => new InvoiceDto(
            r.Id, r.InvoiceNo, r.InvoiceType, r.OriginalInvoiceId, r.MooringContractId,
            r.DepartmentId, r.CustomerId, r.IssuedAt, r.Status,
            r.NetTotal, r.DiscountTotal, r.VatTotal, r.GrandTotal,
            r.PaidTotal, MoneyMath.Round(r.GrandTotal - r.PaidTotal),
            r.Notes, r.CreatedAt, r.CreatedBy, [])).ToList();

        return Result<InvoicePageDto>.Success(new InvoicePageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetInvoiceByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetInvoiceByIdQuery, InvoiceDto>
{
    public async Task<Result<InvoiceDto>> Handle(GetInvoiceByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var dto = await InvoiceData.LoadAsync(connection, null, query.Id, ct);
        return dto is null
            ? Result<InvoiceDto>.Failure(FinanceData.NotFound("INVOICE_NOT_FOUND", "الفاتورة غير موجودة."))
            : Result<InvoiceDto>.Success(dto);
    }
}

internal sealed class CreateInvoiceHandler(
    IUnitOfWork unitOfWork,
    IPlatformDirectory platformDirectory,
    ICrmDirectory crmDirectory,
    IBillingService billingService)
    : ICommandHandler<CreateInvoiceCommand, InvoiceDto>
{
    public async Task<Result<InvoiceDto>> Handle(CreateInvoiceCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.Lines is null || req.Lines.Count == 0)
            return Result<InvoiceDto>.Failure(FinanceData.Validation("الفاتورة لازم تحتوي على بند واحد على الأقل."));

        if (await platformDirectory.FindDepartmentAsync(req.DepartmentId, ct) is null)
            return Result<InvoiceDto>.Failure(FinanceData.Validation("القسم غير موجود."));

        if (req.CustomerId is { } cId && await crmDirectory.FindCustomerAsync(cId, ct) is null)
            return Result<InvoiceDto>.Failure(FinanceData.Validation("العميل غير موجود."));

        var taxRates = (await platformDirectory.GetTaxRatesAsync(ct)).ToDictionary(t => t.Id);
        var settings = await platformDirectory.GetTenantSettingsAsync(ct);
        var pricesIncludeTax = settings?.PricesIncludeTax ?? false;

        var internalLines = new List<CreateInvoiceLineInternalRequest>(req.Lines.Count);
        foreach (var line in req.Lines)
        {
            if (line.Quantity <= 0)
                return Result<InvoiceDto>.Failure(FinanceData.Validation("الكمية لازم تكون أكبر من صفر."));
            if (line.UnitPrice < 0)
                return Result<InvoiceDto>.Failure(FinanceData.Validation("سعر الوحدة لا يمكن أن يكون سالبًا."));

            decimal vatPercent = 0m;
            if (line.TaxRateId is { } trId)
            {
                if (!taxRates.TryGetValue(trId, out var tr))
                    return Result<InvoiceDto>.Failure(FinanceData.Validation("فئة الضريبة غير موجودة."));
                vatPercent = tr.RatePercent;
            }

            internalLines.Add(new CreateInvoiceLineInternalRequest(
                line.LineKind,
                null,
                null,
                line.ServiceItemId,
                null,
                null,
                null,
                null,
                line.Description,
                line.Quantity,
                line.UnitPrice,
                line.DiscountProgramId,
                line.DiscountAmount ?? 0m,
                line.TaxRateId,
                vatPercent,
                pricesIncludeTax));
        }

        var issued = await billingService.CreateAndIssueInvoiceAsync(
            command.ActorUserId,
            new CreateInvoiceInternalRequest(req.DepartmentId, req.CustomerId, req.MooringContractId, req.Notes, internalLines),
            ct);
        if (issued.IsFailure)
            return Result<InvoiceDto>.Failure(issued.Error);

        var dto = await InvoiceData.LoadAsync(unitOfWork.Connection, unitOfWork.Transaction, issued.Value.InvoiceId, ct)
            ?? throw new InvalidOperationException("The created invoice could not be reloaded.");
        return Result<InvoiceDto>.Success(dto);
    }
}

internal sealed class VoidInvoiceHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog)
    : ICommandHandler<VoidInvoiceCommand, InvoiceDto>
{
    public async Task<Result<InvoiceDto>> Handle(VoidInvoiceCommand command, CancellationToken ct)
    {
        var reason = FinanceData.NormalizeOptional(command.Request.Reason);
        if (string.IsNullOrEmpty(reason))
            return Result<InvoiceDto>.Failure(FinanceData.Validation("سبب الإلغاء مطلوب."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await InvoiceData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<InvoiceDto>.Failure(FinanceData.NotFound("INVOICE_NOT_FOUND", "الفاتورة غير موجودة."));
        if (existing.Status == 3)
            return Result<InvoiceDto>.Failure(FinanceData.Conflict("INVOICE_ALREADY_VOID", "الفاتورة ملغاة بالفعل."));
        if (existing.PaidTotal > 0)
            return Result<InvoiceDto>.Failure(FinanceData.Validation("لا يمكن إلغاء فاتورة مسددة بالكامل أو جزئيًا؛ استخدم إشعار دائن أو رد مبلغ."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE fin.Invoices SET Status = 3, Notes = CONCAT(ISNULL(Notes, ''), N' | إلغاء: ', @Reason) WHERE Id = @Id",
            new { Id = command.Id, Reason = reason }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Cancel, "Invoice", command.Id.ToString(),
            $"إلغاء فاتورة #{existing.InvoiceNo}: {reason}", ct);

        var updated = await InvoiceData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The voided invoice could not be reloaded.");
        return Result<InvoiceDto>.Success(updated);
    }
}
