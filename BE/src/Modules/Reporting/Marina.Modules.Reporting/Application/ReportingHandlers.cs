using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Reporting.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Reporting.Application;

public sealed record GetAccountBalancesReportQuery(int? DepartmentId) : IQuery<IReadOnlyList<AccountBalanceReportDto>>;
public sealed record GetOutstandingInvoicesReportQuery(int? DepartmentId) : IQuery<IReadOnlyList<OutstandingInvoiceReportDto>>;
public sealed record GetOwnerBalancesReportQuery(int? OwnerId) : IQuery<IReadOnlyList<OwnerBalanceReportDto>>;
public sealed record GetAssetsReportQuery(int? DepartmentId, byte? Status) : IQuery<IReadOnlyList<AssetOverviewReportDto>>;
public sealed record GetActiveMooringContractsReportQuery : IQuery<IReadOnlyList<ActiveMooringContractReportDto>>;

internal sealed class GetAccountBalancesReportHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetAccountBalancesReportQuery, IReadOnlyList<AccountBalanceReportDto>>
{
    public async Task<Result<IReadOnlyList<AccountBalanceReportDto>>> Handle(GetAccountBalancesReportQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var whereSql = query.DepartmentId is not null ? " WHERE DepartmentId = @DepartmentId" : string.Empty;
        var rows = (await connection.QueryAsync<AccountBalanceReportDto>(new CommandDefinition(
            "SELECT MoneyAccountId, NameAr, AccountType, DepartmentId, RTRIM(CurrencyCode) AS CurrencyCode, OpeningBalance, MovementTotal, CurrentBalance FROM fin.vw_AccountBalances"
            + whereSql + " ORDER BY MoneyAccountId",
            new { query.DepartmentId }, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<AccountBalanceReportDto>>.Success(rows);
    }
}

internal sealed class GetOutstandingInvoicesReportHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetOutstandingInvoicesReportQuery, IReadOnlyList<OutstandingInvoiceReportDto>>
{
    public async Task<Result<IReadOnlyList<OutstandingInvoiceReportDto>>> Handle(GetOutstandingInvoicesReportQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var whereSql = query.DepartmentId is not null
            ? " WHERE DepartmentId = @DepartmentId AND OutstandingAmount > 0"
            : " WHERE OutstandingAmount > 0";
        var rows = (await connection.QueryAsync<OutstandingInvoiceReportDto>(new CommandDefinition(
            "SELECT InvoiceId, InvoiceNo, DepartmentId, CustomerId, IssuedAt, GrandTotal, PaidTotal, OutstandingAmount FROM fin.vw_OutstandingInvoices"
            + whereSql + " ORDER BY IssuedAt DESC",
            new { query.DepartmentId }, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<OutstandingInvoiceReportDto>>.Success(rows);
    }
}

internal sealed class GetOwnerBalancesReportHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetOwnerBalancesReportQuery, IReadOnlyList<OwnerBalanceReportDto>>
{
    public async Task<Result<IReadOnlyList<OwnerBalanceReportDto>>> Handle(GetOwnerBalancesReportQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var whereSql = query.OwnerId is not null ? " WHERE OwnerId = @OwnerId" : string.Empty;
        var rows = (await connection.QueryAsync<OwnerBalanceReportDto>(new CommandDefinition(
            "SELECT OwnerId, EarnedTotal, PaidTotal, Balance FROM fin.vw_OwnerBalances"
            + whereSql + " ORDER BY OwnerId",
            new { query.OwnerId }, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<OwnerBalanceReportDto>>.Success(rows);
    }
}

internal sealed class GetAssetsReportHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetAssetsReportQuery, IReadOnlyList<AssetOverviewReportDto>>
{
    public async Task<Result<IReadOnlyList<AssetOverviewReportDto>>> Handle(GetAssetsReportQuery query, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();
        if (query.DepartmentId is { } dId) { conditions.Add("DepartmentId = @DepartmentId"); parameters.Add("DepartmentId", dId); }
        if (query.Status is { } st) { conditions.Add("Status = @Status"); parameters.Add("Status", st); }
        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<AssetOverviewReportDto>(new CommandDefinition(
            "SELECT AssetId, Name, RegistrationNo, Status, IsOperated, AssetTypeId, RTRIM(AssetTypeCode) AS AssetTypeCode, AssetTypeNameAr, DepartmentId FROM ops.vw_Assets"
            + whereSql + " ORDER BY AssetId",
            parameters, cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<AssetOverviewReportDto>>.Success(rows);
    }
}

internal sealed class GetActiveMooringContractsReportHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetActiveMooringContractsReportQuery, IReadOnlyList<ActiveMooringContractReportDto>>
{
    public async Task<Result<IReadOnlyList<ActiveMooringContractReportDto>>> Handle(GetActiveMooringContractsReportQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<ActiveMooringContractReportDto>(new CommandDefinition(
            "SELECT ContractId, ContractNo, AssetId, OwnerId, BillingCycle, RateAmount, StartDate, EndDate, Status FROM ops.vw_ActiveMooringContracts ORDER BY StartDate DESC",
            cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<ActiveMooringContractReportDto>>.Success(rows);
    }
}
