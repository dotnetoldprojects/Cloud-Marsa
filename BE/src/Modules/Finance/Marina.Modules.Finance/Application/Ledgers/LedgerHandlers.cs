using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Finance.Application.Ledgers;

public sealed record GetCommissionLedgerQuery(
    int? UserId,
    int? DriverId,
    bool? UnpaidOnly) : IQuery<IReadOnlyList<CommissionLedgerDto>>;

public sealed record GetRevenueShareLedgerQuery(
    int? OwnerId,
    bool? UnpaidOnly) : IQuery<IReadOnlyList<RevenueShareLedgerDto>>;

internal sealed class GetCommissionLedgerHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetCommissionLedgerQuery, IReadOnlyList<CommissionLedgerDto>>
{
    public async Task<Result<IReadOnlyList<CommissionLedgerDto>>> Handle(GetCommissionLedgerQuery query, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.UserId is { } userId) { conditions.Add("c.UserId = @UserId"); parameters.Add("UserId", userId); }
        if (query.DriverId is { } driverId) { conditions.Add("c.DriverId = @DriverId"); parameters.Add("DriverId", driverId); }
        if (query.UnpaidOnly is true)
        {
            conditions.Add("c.EntryType = 1 AND NOT EXISTS (SELECT 1 FROM fin.CommissionLedger r WHERE r.ReversedEntryId = c.Id)");
            conditions.Add("NOT EXISTS (SELECT 1 FROM fin.CommissionPayoutLines pl WHERE pl.CommissionLedgerId = c.Id)");
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<CommissionLedgerDto>(new CommandDefinition(
            $"""
             SELECT c.Id, c.InvoiceLineId, c.RecipientKind, c.UserId, c.DriverId, c.CalcMethod,
                    c.RuleValue, c.BaseAmount, c.CommissionAmount, c.EntryType, c.ReversedEntryId, c.CreatedAt
             FROM fin.CommissionLedger c
             {whereSql}
             ORDER BY c.Id DESC
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<CommissionLedgerDto>>.Success(rows);
    }
}

internal sealed class GetRevenueShareLedgerHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetRevenueShareLedgerQuery, IReadOnlyList<RevenueShareLedgerDto>>
{
    public async Task<Result<IReadOnlyList<RevenueShareLedgerDto>>> Handle(GetRevenueShareLedgerQuery query, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.OwnerId is { } ownerId) { conditions.Add("s.OwnerId = @OwnerId"); parameters.Add("OwnerId", ownerId); }
        if (query.UnpaidOnly is true)
        {
            conditions.Add("s.EntryType = 1 AND NOT EXISTS (SELECT 1 FROM fin.RevenueShareLedger r WHERE r.ReversedEntryId = s.Id)");
            conditions.Add("NOT EXISTS (SELECT 1 FROM fin.OwnerPayoutLines pl WHERE pl.RevenueShareLedgerId = s.Id)");
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<RevenueShareLedgerDto>(new CommandDefinition(
            $"""
             SELECT s.Id, s.InvoiceLineId, s.OwnerId, s.OwnershipPercent, s.MarinaSharePercent,
                    s.BaseAmount, s.ShareAmount, s.EntryType, s.ReversedEntryId, s.CreatedAt
             FROM fin.RevenueShareLedger s
             {whereSql}
             ORDER BY s.Id DESC
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<RevenueShareLedgerDto>>.Success(rows);
    }
}
