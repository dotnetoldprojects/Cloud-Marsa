using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.MoneyAccounts;

public sealed record GetMoneyAccountsQuery(bool? IsActive, int? DepartmentId, byte? AccountType) : IQuery<IReadOnlyList<MoneyAccountDto>>;

public sealed record CreateMoneyAccountCommand(int ActorUserId, CreateMoneyAccountRequest Request) : ICommand<MoneyAccountDto>;

public sealed record UpdateMoneyAccountCommand(int ActorUserId, int Id, UpdateMoneyAccountRequest Request) : ICommand<MoneyAccountDto>;

public sealed record TransferMoneyCommand(int ActorUserId, TransferMoneyRequest Request) : ICommand<Guid>;

public sealed record GetMoneyTransactionsQuery(int? Page, int? PageSize, int? MoneyAccountId, byte? TransactionType) : IQuery<MoneyTransactionPageDto>;

public sealed record CreateMoneyTransactionCommand(int ActorUserId, CreateMoneyTransactionRequest Request) : ICommand<MoneyTransactionDto>;

internal static class MoneyAccountData
{
    public static async Task<MoneyAccountDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<MoneyAccountDto>(new CommandDefinition(
            """
            SELECT a.Id, a.AccountType, a.NameAr, RTRIM(a.CurrencyCode) AS CurrencyCode,
                   a.DepartmentId, a.OwnerUserId, a.BankName, a.Iban, a.OpeningBalance,
                   ISNULL(b.CurrentBalance, a.OpeningBalance) AS CurrentBalance, a.IsActive
            FROM fin.MoneyAccounts a
            LEFT JOIN fin.vw_AccountBalances b ON b.MoneyAccountId = a.Id
            WHERE a.Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));
}

internal sealed class GetMoneyAccountsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetMoneyAccountsQuery, IReadOnlyList<MoneyAccountDto>>
{
    public async Task<Result<IReadOnlyList<MoneyAccountDto>>> Handle(GetMoneyAccountsQuery query, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.IsActive is { } isActive) { conditions.Add("a.IsActive = @IsActive"); parameters.Add("IsActive", isActive); }
        if (query.DepartmentId is { } deptId) { conditions.Add("a.DepartmentId = @DepartmentId"); parameters.Add("DepartmentId", deptId); }
        if (query.AccountType is { } accType) { conditions.Add("a.AccountType = @AccountType"); parameters.Add("AccountType", accType); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<MoneyAccountDto>(new CommandDefinition(
            $"""
             SELECT a.Id, a.AccountType, a.NameAr, RTRIM(a.CurrencyCode) AS CurrencyCode,
                    a.DepartmentId, a.OwnerUserId, a.BankName, a.Iban, a.OpeningBalance,
                    ISNULL(b.CurrentBalance, a.OpeningBalance) AS CurrentBalance, a.IsActive
             FROM fin.MoneyAccounts a
             LEFT JOIN fin.vw_AccountBalances b ON b.MoneyAccountId = a.Id
             {whereSql}
             ORDER BY a.Id
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<MoneyAccountDto>>.Success(rows);
    }
}

internal sealed class CreateMoneyAccountHandler(
    IUnitOfWork unitOfWork,
    IPlatformDirectory platformDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateMoneyAccountCommand, MoneyAccountDto>
{
    public async Task<Result<MoneyAccountDto>> Handle(CreateMoneyAccountCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.AccountType is < 1 or > 3)
            return Result<MoneyAccountDto>.Failure(FinanceData.Validation("نوع الحساب لازم يكون 1 (خزنة) أو 2 (بنك) أو 3 (محفظة مزود)."));

        var nameAr = (req.NameAr ?? string.Empty).Trim();
        if (nameAr.Length is 0 or > 80)
            return Result<MoneyAccountDto>.Failure(FinanceData.Validation("اسم الحساب مطلوب (حتى 80 حرفًا)."));

        if (req.DepartmentId is { } deptId && await platformDirectory.FindDepartmentAsync(deptId, ct) is null)
            return Result<MoneyAccountDto>.Failure(FinanceData.Validation("القسم غير موجود."));

        var currency = (req.CurrencyCode ?? "SAR").Trim().ToUpperInvariant();
        if (currency.Length != 3)
            return Result<MoneyAccountDto>.Failure(FinanceData.Validation("رمز العملة لازم يكون 3 حروف."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.MoneyAccounts
                (AccountType, NameAr, CurrencyCode, DepartmentId, OwnerUserId, BankName, Iban, OpeningBalance, IsActive)
            OUTPUT INSERTED.Id
            VALUES
                (@AccountType, @NameAr, @CurrencyCode, @DepartmentId, @OwnerUserId, @BankName, @Iban, @OpeningBalance, @IsActive)
            """,
            new
            {
                req.AccountType,
                NameAr = nameAr,
                CurrencyCode = currency,
                req.DepartmentId,
                req.OwnerUserId,
                BankName = FinanceData.NormalizeOptional(req.BankName),
                Iban = FinanceData.NormalizeOptional(req.Iban),
                OpeningBalance = MoneyMath.Round(req.OpeningBalance ?? 0m),
                IsActive = req.IsActive ?? true
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "MoneyAccount", id.ToString(), $"إنشاء حساب مالي: {nameAr}", ct);

        var created = await MoneyAccountData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created money account could not be reloaded.");
        return Result<MoneyAccountDto>.Success(created);
    }
}

internal sealed class UpdateMoneyAccountHandler(
    IUnitOfWork unitOfWork,
    IPlatformDirectory platformDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateMoneyAccountCommand, MoneyAccountDto>
{
    public async Task<Result<MoneyAccountDto>> Handle(UpdateMoneyAccountCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var nameAr = (req.NameAr ?? string.Empty).Trim();
        if (nameAr.Length is 0 or > 80)
            return Result<MoneyAccountDto>.Failure(FinanceData.Validation("اسم الحساب مطلوب (حتى 80 حرفًا)."));

        if (req.DepartmentId is { } deptId && await platformDirectory.FindDepartmentAsync(deptId, ct) is null)
            return Result<MoneyAccountDto>.Failure(FinanceData.Validation("القسم غير موجود."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await MoneyAccountData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<MoneyAccountDto>.Failure(FinanceData.NotFound("MONEY_ACCOUNT_NOT_FOUND", "الحساب المالي غير موجود."));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE fin.MoneyAccounts
            SET NameAr = @NameAr,
                DepartmentId = @DepartmentId,
                OwnerUserId = @OwnerUserId,
                BankName = @BankName,
                Iban = @Iban,
                IsActive = @IsActive
            WHERE Id = @Id
            """,
            new
            {
                Id = command.Id,
                NameAr = nameAr,
                req.DepartmentId,
                req.OwnerUserId,
                BankName = FinanceData.NormalizeOptional(req.BankName),
                Iban = FinanceData.NormalizeOptional(req.Iban),
                req.IsActive
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "MoneyAccount", command.Id.ToString(), $"تعديل حساب مالي: {nameAr}", ct);

        var updated = await MoneyAccountData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The updated money account could not be reloaded.");
        return Result<MoneyAccountDto>.Success(updated);
    }
}

internal sealed class TransferMoneyHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<TransferMoneyCommand, Guid>
{
    public async Task<Result<Guid>> Handle(TransferMoneyCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.FromAccountId == req.ToAccountId)
            return Result<Guid>.Failure(FinanceData.Validation("لا يمكن التحويل لنفس الحساب."));
        if (req.Amount <= 0)
            return Result<Guid>.Failure(FinanceData.Validation("مبلغ التحويل لازم يكون أكبر من صفر."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var fromAcc = await MoneyAccountData.LoadAsync(connection, transaction, req.FromAccountId, ct);
        if (fromAcc is null || !fromAcc.IsActive)
            return Result<Guid>.Failure(FinanceData.Validation("الحساب المحول منه غير موجود أو غير مفعل."));

        var toAcc = await MoneyAccountData.LoadAsync(connection, transaction, req.ToAccountId, ct);
        if (toAcc is null || !toAcc.IsActive)
            return Result<Guid>.Failure(FinanceData.Validation("الحساب المحول إليه غير موجود أو غير مفعل."));

        var groupId = Guid.NewGuid();
        var now = clock.UtcNow;
        var amount = MoneyMath.Round(req.Amount);
        var desc = FinanceData.NormalizeOptional(req.Description) ?? $"تحويل من {fromAcc.NameAr} إلى {toAcc.NameAr}";

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO fin.MoneyTransactions
                (MoneyAccountId, Amount, TransactionType, TransferGroupId, Description, OccurredAt, CreatedBy)
            VALUES
                (@FromAccountId, @NegAmount, 4, @GroupId, @Desc, @Now, @UserId),
                (@ToAccountId, @PosAmount, 4, @GroupId, @Desc, @Now, @UserId)
            """,
            new
            {
                req.FromAccountId,
                req.ToAccountId,
                NegAmount = -amount,
                PosAmount = amount,
                GroupId = groupId,
                Desc = desc,
                Now = now,
                UserId = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "MoneyTransfer", groupId.ToString(),
            $"تحويل {amount:0.00} من حساب #{req.FromAccountId} إلى #{req.ToAccountId}", ct);

        return Result<Guid>.Success(groupId);
    }
}

internal sealed class GetMoneyTransactionsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetMoneyTransactionsQuery, MoneyTransactionPageDto>
{
    public async Task<Result<MoneyTransactionPageDto>> Handle(GetMoneyTransactionsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FinanceData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.MoneyAccountId is { } accId) { conditions.Add("MoneyAccountId = @MoneyAccountId"); parameters.Add("MoneyAccountId", accId); }
        if (query.TransactionType is { } txType) { conditions.Add("TransactionType = @TransactionType"); parameters.Add("TransactionType", txType); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.MoneyTransactions" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<MoneyTransactionDto>(new CommandDefinition(
            $"""
             SELECT Id, MoneyAccountId, Amount, TransactionType, PaymentId, ExpensePaymentId,
                    ProviderSettlementId, TransferGroupId, Description, OccurredAt, CreatedBy
             FROM fin.MoneyTransactions
             {whereSql}
             ORDER BY OccurredAt DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<MoneyTransactionPageDto>.Success(new MoneyTransactionPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class CreateMoneyTransactionHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateMoneyTransactionCommand, MoneyTransactionDto>
{
    public async Task<Result<MoneyTransactionDto>> Handle(CreateMoneyTransactionCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.TransactionType is not (3 or 7))
            return Result<MoneyTransactionDto>.Failure(FinanceData.Validation("الحركة اليدوية لازم تكون 3 (إيراد آخر) أو 7 (تسوية/تعديل)."));
        if (req.Amount == 0 || (req.TransactionType == 3 && req.Amount < 0))
            return Result<MoneyTransactionDto>.Failure(FinanceData.Validation("المبلغ غير صالح."));

        var desc = FinanceData.NormalizeOptional(req.Description);
        if (string.IsNullOrEmpty(desc))
            return Result<MoneyTransactionDto>.Failure(FinanceData.Validation("الوصف مطلوب."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var acc = await MoneyAccountData.LoadAsync(connection, transaction, req.MoneyAccountId, ct);
        if (acc is null || !acc.IsActive)
            return Result<MoneyTransactionDto>.Failure(FinanceData.Validation("الحساب المالي غير موجود أو غير مفعل."));

        var amount = MoneyMath.Round(req.Amount);
        var now = clock.UtcNow;

        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO fin.MoneyTransactions (MoneyAccountId, Amount, TransactionType, Description, OccurredAt, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES (@MoneyAccountId, @Amount, @TransactionType, @Description, @OccurredAt, @CreatedBy)
            """,
            new
            {
                req.MoneyAccountId,
                Amount = amount,
                req.TransactionType,
                Description = desc,
                OccurredAt = now,
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "MoneyTransaction", id.ToString(),
            $"حركة مالية يدوية #{id} بمبلغ {amount:0.00}", ct);

        var created = await connection.QuerySingleAsync<MoneyTransactionDto>(new CommandDefinition(
            """
            SELECT Id, MoneyAccountId, Amount, TransactionType, PaymentId, ExpensePaymentId,
                   ProviderSettlementId, TransferGroupId, Description, OccurredAt, CreatedBy
            FROM fin.MoneyTransactions WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));

        return Result<MoneyTransactionDto>.Success(created);
    }
}
