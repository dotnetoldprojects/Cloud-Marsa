using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.Modules.Procurement.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.Expenses;

public sealed record GetExpenseCategoriesQuery(bool? IsActive = null) : IQuery<IReadOnlyList<ExpenseCategoryDto>>;
public sealed record CreateExpenseCategoryCommand(int ActorUserId, CreateExpenseCategoryRequest Request) : ICommand<ExpenseCategoryDto>;
public sealed record UpdateExpenseCategoryCommand(int ActorUserId, int Id, UpdateExpenseCategoryRequest Request) : ICommand<ExpenseCategoryDto>;

public sealed record GetExpensesQuery(int? Page, int? PageSize, int? CategoryId, int? DepartmentId, byte? Status) : IQuery<ExpensePageDto>;
public sealed record GetExpenseByIdQuery(int Id) : IQuery<ExpenseDto>;
public sealed record CreateExpenseCommand(int ActorUserId, CreateExpenseRequest Request) : ICommand<ExpenseDto>;
public sealed record ApproveExpenseCommand(int ActorUserId, int Id) : ICommand<ExpenseDto>;
public sealed record VoidExpenseCommand(int ActorUserId, int Id) : ICommand<ExpenseDto>;
public sealed record PayExpenseCommand(int ActorUserId, int Id, PayExpenseRequest Request) : ICommand<int>;

internal static class ExpenseData
{
    public static async Task<ExpenseDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<ExpenseDto>(new CommandDefinition(
            """
            SELECT Id, ExpenseNo, CategoryId, SupplierId, DepartmentId, AssetId, MaintenanceId,
                   ExpenseDate, Description, SupplierInvoiceNo, NetAmount, TaxRateId, VatPercent,
                   VatAmount, TotalAmount, IsValidTaxInvoice, Status, ApprovedBy, ApprovedAt, CreatedAt, CreatedBy
            FROM fin.Expenses
            WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));
}

internal sealed class GetExpenseCategoriesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetExpenseCategoriesQuery, IReadOnlyList<ExpenseCategoryDto>>
{
    public async Task<Result<IReadOnlyList<ExpenseCategoryDto>>> Handle(GetExpenseCategoriesQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var whereSql = query.IsActive is { } isActive ? " WHERE IsActive = @IsActive" : string.Empty;
        var rows = (await connection.QueryAsync<ExpenseCategoryDto>(new CommandDefinition(
            "SELECT Id, ParentId, RTRIM(Code) AS Code, NameAr, IsActive FROM fin.ExpenseCategories" + whereSql + " ORDER BY Id",
            new { query.IsActive }, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<ExpenseCategoryDto>>.Success(rows);
    }
}

internal sealed class CreateExpenseCategoryHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CreateExpenseCategoryCommand, ExpenseCategoryDto>
{
    public async Task<Result<ExpenseCategoryDto>> Handle(CreateExpenseCategoryCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var code = (req.Code ?? string.Empty).Trim().ToUpperInvariant();
        var nameAr = (req.NameAr ?? string.Empty).Trim();
        if (code.Length is < 2 or > 20)
            return Result<ExpenseCategoryDto>.Failure(FinanceData.Validation("كود التصنيف مطلوب (2-20 حرف)."));
        if (nameAr.Length is 0 or > 100)
            return Result<ExpenseCategoryDto>.Failure(FinanceData.Validation("اسم التصنيف مطلوب (حتى 100 حرف)."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.ExpenseCategories WHERE Code = @Code",
            new { Code = code }, transaction, cancellationToken: ct));
        if (taken > 0)
            return Result<ExpenseCategoryDto>.Failure(FinanceData.Conflict("EXPENSE_CATEGORY_CODE_TAKEN", "كود تصنيف المصروف مستخدم مسبقًا."));

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.ExpenseCategories (ParentId, Code, NameAr, IsActive)
            OUTPUT INSERTED.Id
            VALUES (@ParentId, @Code, @NameAr, @IsActive)
            """,
            new { req.ParentId, Code = code, NameAr = nameAr, IsActive = req.IsActive ?? true },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "ExpenseCategory", id.ToString(), $"إنشاء تصنيف مصروف: {nameAr}", ct);

        var created = await connection.QuerySingleAsync<ExpenseCategoryDto>(new CommandDefinition(
            "SELECT Id, ParentId, RTRIM(Code) AS Code, NameAr, IsActive FROM fin.ExpenseCategories WHERE Id = @Id",
            new { Id = id }, transaction, cancellationToken: ct));
        return Result<ExpenseCategoryDto>.Success(created);
    }
}

internal sealed class UpdateExpenseCategoryHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateExpenseCategoryCommand, ExpenseCategoryDto>
{
    public async Task<Result<ExpenseCategoryDto>> Handle(UpdateExpenseCategoryCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var code = (req.Code ?? string.Empty).Trim().ToUpperInvariant();
        var nameAr = (req.NameAr ?? string.Empty).Trim();
        if (code.Length is < 2 or > 20 || nameAr.Length is 0 or > 100)
            return Result<ExpenseCategoryDto>.Failure(FinanceData.Validation("بيانات التصنيف غير صالحة."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.ExpenseCategories WHERE Id = @Id",
            new { Id = command.Id }, transaction, cancellationToken: ct));
        if (exists == 0)
            return Result<ExpenseCategoryDto>.Failure(FinanceData.NotFound("EXPENSE_CATEGORY_NOT_FOUND", "تصنيف المصروف غير موجود."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE fin.ExpenseCategories SET ParentId = @ParentId, Code = @Code, NameAr = @NameAr, IsActive = @IsActive WHERE Id = @Id",
            new { Id = command.Id, req.ParentId, Code = code, NameAr = nameAr, req.IsActive },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "ExpenseCategory", command.Id.ToString(), $"تعديل تصنيف مصروف: {nameAr}", ct);

        var updated = await connection.QuerySingleAsync<ExpenseCategoryDto>(new CommandDefinition(
            "SELECT Id, ParentId, RTRIM(Code) AS Code, NameAr, IsActive FROM fin.ExpenseCategories WHERE Id = @Id",
            new { Id = command.Id }, transaction, cancellationToken: ct));
        return Result<ExpenseCategoryDto>.Success(updated);
    }
}

internal sealed class GetExpensesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetExpensesQuery, ExpensePageDto>
{
    public async Task<Result<ExpensePageDto>> Handle(GetExpensesQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FinanceData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.CategoryId is { } catId) { conditions.Add("CategoryId = @CategoryId"); parameters.Add("CategoryId", catId); }
        if (query.DepartmentId is { } deptId) { conditions.Add("DepartmentId = @DepartmentId"); parameters.Add("DepartmentId", deptId); }
        if (query.Status is { } st) { conditions.Add("Status = @Status"); parameters.Add("Status", st); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.Expenses" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<ExpenseDto>(new CommandDefinition(
            $"""
             SELECT Id, ExpenseNo, CategoryId, SupplierId, DepartmentId, AssetId, MaintenanceId,
                    ExpenseDate, Description, SupplierInvoiceNo, NetAmount, TaxRateId, VatPercent,
                    VatAmount, TotalAmount, IsValidTaxInvoice, Status, ApprovedBy, ApprovedAt, CreatedAt, CreatedBy
             FROM fin.Expenses
             {whereSql}
             ORDER BY ExpenseDate DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<ExpensePageDto>.Success(new ExpensePageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetExpenseByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetExpenseByIdQuery, ExpenseDto>
{
    public async Task<Result<ExpenseDto>> Handle(GetExpenseByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var dto = await ExpenseData.LoadAsync(connection, null, query.Id, ct);
        return dto is null
            ? Result<ExpenseDto>.Failure(FinanceData.NotFound("EXPENSE_NOT_FOUND", "المصروف غير موجود."))
            : Result<ExpenseDto>.Success(dto);
    }
}

internal sealed class CreateExpenseHandler(
    IUnitOfWork unitOfWork,
    IDocumentSequenceService sequences,
    IPlatformDirectory platformDirectory,
    IProcurementDirectory procurementDirectory,
    IFleetDirectory fleetDirectory,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateExpenseCommand, ExpenseDto>
{
    public async Task<Result<ExpenseDto>> Handle(CreateExpenseCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var desc = (req.Description ?? string.Empty).Trim();
        if (desc.Length is 0 or > 250)
            return Result<ExpenseDto>.Failure(FinanceData.Validation("وصف المصروف مطلوب (حتى 250 حرفًا)."));
        if (req.NetAmount <= 0)
            return Result<ExpenseDto>.Failure(FinanceData.Validation("صافي المصروف لازم يكون أكبر من صفر."));

        if (req.DepartmentId is { } deptId && await platformDirectory.FindDepartmentAsync(deptId, ct) is null)
            return Result<ExpenseDto>.Failure(FinanceData.Validation("القسم غير موجود."));
        if (req.SupplierId is { } supId && await procurementDirectory.FindSupplierAsync(supId, ct) is null)
            return Result<ExpenseDto>.Failure(FinanceData.Validation("المورد غير موجود."));
        if (req.AssetId is { } assetId && await fleetDirectory.FindAssetAsync(assetId, ct) is null)
            return Result<ExpenseDto>.Failure(FinanceData.Validation("الأصل غير موجود."));

        decimal vatPercent = 0m;
        if (req.TaxRateId is { } trId)
        {
            var tr = (await platformDirectory.GetTaxRatesAsync(ct)).FirstOrDefault(t => t.Id == trId);
            if (tr is null)
                return Result<ExpenseDto>.Failure(FinanceData.Validation("فئة الضريبة غير موجودة."));
            vatPercent = tr.RatePercent;
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var catExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.ExpenseCategories WHERE Id = @Id AND IsActive = 1",
            new { Id = req.CategoryId }, transaction, cancellationToken: ct));
        if (catExists == 0)
            return Result<ExpenseDto>.Failure(FinanceData.Validation("تصنيف المصروف غير موجود أو غير مفعل."));

        var net = MoneyMath.Round(req.NetAmount);
        var vat = MoneyMath.Round(net * (vatPercent / 100m));
        var total = MoneyMath.Round(net + vat);
        var (expenseNo, _) = await sequences.NextAsync("EXPENSE", ct);

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.Expenses
                (ExpenseNo, CategoryId, SupplierId, DepartmentId, AssetId, MaintenanceId, ExpenseDate,
                 Description, SupplierInvoiceNo, NetAmount, TaxRateId, VatPercent, VatAmount, TotalAmount,
                 IsValidTaxInvoice, Status, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@ExpenseNo, @CategoryId, @SupplierId, @DepartmentId, @AssetId, @MaintenanceId, @ExpenseDate,
                 @Description, @SupplierInvoiceNo, @NetAmount, @TaxRateId, @VatPercent, @VatAmount, @TotalAmount,
                 @IsValidTaxInvoice, 1, @CreatedBy)
            """,
            new
            {
                ExpenseNo = expenseNo,
                req.CategoryId,
                req.SupplierId,
                req.DepartmentId,
                req.AssetId,
                req.MaintenanceId,
                ExpenseDate = (req.ExpenseDate ?? clock.UtcNow).Date,
                Description = desc,
                SupplierInvoiceNo = FinanceData.NormalizeOptional(req.SupplierInvoiceNo),
                NetAmount = net,
                req.TaxRateId,
                VatPercent = vatPercent,
                VatAmount = vat,
                TotalAmount = total,
                IsValidTaxInvoice = req.IsValidTaxInvoice ?? false,
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "Expense", id.ToString(),
            $"إنشاء مصروف رقم {expenseNo} بقيمة {total:0.00}", ct);

        var created = await ExpenseData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created expense could not be reloaded.");
        return Result<ExpenseDto>.Success(created);
    }
}

internal sealed class ApproveExpenseHandler(IUnitOfWork unitOfWork, IClock clock, IAuditLogWriter auditLog)
    : ICommandHandler<ApproveExpenseCommand, ExpenseDto>
{
    public async Task<Result<ExpenseDto>> Handle(ApproveExpenseCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await ExpenseData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<ExpenseDto>.Failure(FinanceData.NotFound("EXPENSE_NOT_FOUND", "المصروف غير موجود."));
        if (existing.Status != 1)
            return Result<ExpenseDto>.Failure(FinanceData.Conflict("INVALID_EXPENSE_STATUS", "لا يمكن اعتماد إلا مصروف في حالة مسودة."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE fin.Expenses SET Status = 2, ApprovedBy = @UserId, ApprovedAt = @Now WHERE Id = @Id",
            new { Id = command.Id, UserId = command.ActorUserId, Now = clock.UtcNow },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Approve, "Expense", command.Id.ToString(),
            $"اعتماد مصروف #{existing.ExpenseNo}", ct);

        var updated = await ExpenseData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The approved expense could not be reloaded.");
        return Result<ExpenseDto>.Success(updated);
    }
}

internal sealed class VoidExpenseHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<VoidExpenseCommand, ExpenseDto>
{
    public async Task<Result<ExpenseDto>> Handle(VoidExpenseCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await ExpenseData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<ExpenseDto>.Failure(FinanceData.NotFound("EXPENSE_NOT_FOUND", "المصروف غير موجود."));
        if (existing.Status == 3)
            return Result<ExpenseDto>.Failure(FinanceData.Conflict("EXPENSE_ALREADY_VOID", "المصروف ملغي بالفعل."));

        var paidCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.ExpensePayments WHERE ExpenseId = @Id",
            new { Id = command.Id }, transaction, cancellationToken: ct));
        if (paidCount > 0)
            return Result<ExpenseDto>.Failure(FinanceData.Validation("لا يمكن إلغاء مصروف تم صرفه."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE fin.Expenses SET Status = 3 WHERE Id = @Id",
            new { Id = command.Id }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Cancel, "Expense", command.Id.ToString(),
            $"إلغاء مصروف #{existing.ExpenseNo}", ct);

        var updated = await ExpenseData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The voided expense could not be reloaded.");
        return Result<ExpenseDto>.Success(updated);
    }
}

internal sealed class PayExpenseHandler(IUnitOfWork unitOfWork, IClock clock, IAuditLogWriter auditLog)
    : ICommandHandler<PayExpenseCommand, int>
{
    public async Task<Result<int>> Handle(PayExpenseCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.Amount <= 0)
            return Result<int>.Failure(FinanceData.Validation("مبلغ الصرف لازم يكون أكبر من صفر."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var expense = await ExpenseData.LoadAsync(connection, transaction, command.Id, ct);
        if (expense is null)
            return Result<int>.Failure(FinanceData.NotFound("EXPENSE_NOT_FOUND", "المصروف غير موجود."));
        if (expense.Status != 2)
            return Result<int>.Failure(FinanceData.Validation("لا يمكن صرف إلا مصروف معتمد."));

        var amount = MoneyMath.Round(req.Amount);
        var now = clock.UtcNow;

        var epId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.ExpensePayments (ExpenseId, PaymentMethodId, MoneyAccountId, Amount, PaidAt, ReferenceNo, ShiftId, PaidBy)
            OUTPUT INSERTED.Id
            VALUES (@ExpenseId, @PaymentMethodId, @MoneyAccountId, @Amount, @PaidAt, @ReferenceNo, @ShiftId, @PaidBy)
            """,
            new
            {
                ExpenseId = command.Id,
                req.PaymentMethodId,
                req.MoneyAccountId,
                Amount = amount,
                PaidAt = now,
                ReferenceNo = FinanceData.NormalizeOptional(req.ReferenceNo),
                req.ShiftId,
                PaidBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.MoneyTransactions
                (MoneyAccountId, Amount, TransactionType, ExpensePaymentId, Description, OccurredAt, CreatedBy)
            VALUES
                (@MoneyAccountId, @NegAmount, 2, @ExpensePaymentId, @Description, @OccurredAt, @CreatedBy)
            """,
            new
            {
                req.MoneyAccountId,
                NegAmount = -amount,
                ExpensePaymentId = epId,
                Description = $"صرف مصروف #{expense.ExpenseNo}",
                OccurredAt = now,
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "ExpensePayment", epId.ToString(),
            $"صرف مبلغ {amount:0.00} للمصروف #{expense.ExpenseNo}", ct);

        return Result<int>.Success(epId);
    }
}
