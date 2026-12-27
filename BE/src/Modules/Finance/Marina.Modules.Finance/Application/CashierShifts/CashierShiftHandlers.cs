using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.CashierShifts;

public sealed record GetCashierShiftsQuery(int? UserId, bool? OpenOnly) : IQuery<IReadOnlyList<CashierShiftDto>>;

public sealed record OpenCashierShiftCommand(int ActorUserId, OpenCashierShiftRequest Request) : ICommand<CashierShiftDto>;

public sealed record CloseCashierShiftCommand(int ActorUserId, int ShiftId, CloseCashierShiftRequest Request) : ICommand<CashierShiftDto>;

internal static class CashierShiftData
{
    public static async Task<CashierShiftDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<CashierShiftDto>(new CommandDefinition(
            """
            SELECT Id, UserId, MoneyAccountId, StartedAt, ClosedAt, OpeningCash, ClosingCashCounted, Notes,
                   CAST(CASE WHEN ClosedAt IS NULL THEN 1 ELSE 0 END AS bit) AS IsOpen
            FROM fin.CashierShifts
            WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));
}

internal sealed class GetCashierShiftsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetCashierShiftsQuery, IReadOnlyList<CashierShiftDto>>
{
    public async Task<Result<IReadOnlyList<CashierShiftDto>>> Handle(GetCashierShiftsQuery query, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.UserId is { } userId) { conditions.Add("UserId = @UserId"); parameters.Add("UserId", userId); }
        if (query.OpenOnly is true) { conditions.Add("ClosedAt IS NULL"); }
        else if (query.OpenOnly is false) { conditions.Add("ClosedAt IS NOT NULL"); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<CashierShiftDto>(new CommandDefinition(
            $"""
             SELECT Id, UserId, MoneyAccountId, StartedAt, ClosedAt, OpeningCash, ClosingCashCounted, Notes,
                    CAST(CASE WHEN ClosedAt IS NULL THEN 1 ELSE 0 END AS bit) AS IsOpen
             FROM fin.CashierShifts
             {whereSql}
             ORDER BY StartedAt DESC, Id DESC
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<CashierShiftDto>>.Success(rows);
    }
}

internal sealed class OpenCashierShiftHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<OpenCashierShiftCommand, CashierShiftDto>
{
    public async Task<Result<CashierShiftDto>> Handle(OpenCashierShiftCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.OpeningCash < 0)
            return Result<CashierShiftDto>.Failure(FinanceData.Validation("الرصيد الافتتاحي لا يمكن أن يكون سالبًا."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var accActive = await connection.ExecuteScalarAsync<bool?>(new CommandDefinition(
            "SELECT IsActive FROM fin.MoneyAccounts WHERE Id = @Id",
            new { Id = req.MoneyAccountId }, transaction, cancellationToken: ct));
        if (accActive is not true)
            return Result<CashierShiftDto>.Failure(FinanceData.Validation("الحساب المالي غير موجود أو غير مفعل."));

        var openExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM fin.CashierShifts WHERE UserId = @UserId AND ClosedAt IS NULL",
            new { UserId = command.ActorUserId }, transaction, cancellationToken: ct));
        if (openExists > 0)
            return Result<CashierShiftDto>.Failure(FinanceData.Conflict("SHIFT_ALREADY_OPEN", "يوجد وردية مفتوحة بالفعل لهذا المستخدم."));

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO fin.CashierShifts (UserId, MoneyAccountId, StartedAt, OpeningCash, Notes)
            OUTPUT INSERTED.Id
            VALUES (@UserId, @MoneyAccountId, @StartedAt, @OpeningCash, @Notes)
            """,
            new
            {
                UserId = command.ActorUserId,
                req.MoneyAccountId,
                StartedAt = clock.UtcNow,
                OpeningCash = MoneyMath.Round(req.OpeningCash),
                Notes = FinanceData.NormalizeOptional(req.Notes)
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "CashierShift", id.ToString(),
            $"فتح وردية كاشير #{id}", ct);

        var created = await CashierShiftData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The opened cashier shift could not be reloaded.");
        return Result<CashierShiftDto>.Success(created);
    }
}

internal sealed class CloseCashierShiftHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CloseCashierShiftCommand, CashierShiftDto>
{
    public async Task<Result<CashierShiftDto>> Handle(CloseCashierShiftCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.ClosingCashCounted < 0)
            return Result<CashierShiftDto>.Failure(FinanceData.Validation("النقدية المعدودة لا يمكن أن تكون سالبة."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await CashierShiftData.LoadAsync(connection, transaction, command.ShiftId, ct);
        if (existing is null)
            return Result<CashierShiftDto>.Failure(FinanceData.NotFound("SHIFT_NOT_FOUND", "الوردية غير موجودة."));
        if (!existing.IsOpen)
            return Result<CashierShiftDto>.Failure(FinanceData.Conflict("SHIFT_ALREADY_CLOSED", "الوردية مغلقة بالفعل."));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE fin.CashierShifts
            SET ClosedAt = @ClosedAt,
                ClosingCashCounted = @ClosingCashCounted,
                Notes = COALESCE(@Notes, Notes)
            WHERE Id = @Id
            """,
            new
            {
                Id = command.ShiftId,
                ClosedAt = clock.UtcNow,
                ClosingCashCounted = MoneyMath.Round(req.ClosingCashCounted),
                Notes = FinanceData.NormalizeOptional(req.Notes)
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "CashierShift", command.ShiftId.ToString(),
            $"إغلاق وردية كاشير #{command.ShiftId}", ct);

        var updated = await CashierShiftData.LoadAsync(connection, transaction, command.ShiftId, ct)
            ?? throw new InvalidOperationException("The closed cashier shift could not be reloaded.");
        return Result<CashierShiftDto>.Success(updated);
    }
}
