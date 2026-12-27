using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Reports.Models;

namespace Marsa.Client.Features.Reports.Services;

public sealed class ReportsService(IApiClient api)
{
    public Task<ApiResult<IReadOnlyList<AccountBalanceReportDto>>> GetAccountBalancesAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<AccountBalanceReportDto>>("/api/v1/reports/account-balances", ct);

    public Task<ApiResult<IReadOnlyList<OutstandingInvoiceReportDto>>> GetOutstandingInvoicesAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<OutstandingInvoiceReportDto>>("/api/v1/reports/outstanding-invoices", ct);

    public Task<ApiResult<IReadOnlyList<OwnerBalanceReportDto>>> GetOwnerBalancesAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<OwnerBalanceReportDto>>("/api/v1/reports/owner-balances", ct);

    public Task<ApiResult<IReadOnlyList<AssetOverviewReportDto>>> GetAssetsAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<AssetOverviewReportDto>>("/api/v1/reports/assets", ct);

    public Task<ApiResult<IReadOnlyList<ActiveMooringContractReportDto>>> GetActiveMooringContractsAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<ActiveMooringContractReportDto>>("/api/v1/reports/active-mooring-contracts", ct);
}
