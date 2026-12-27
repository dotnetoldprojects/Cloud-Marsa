using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Treasury.Models;

namespace Marsa.Client.Features.Treasury.Services;

public sealed class TreasuryService(IApiClient api)
{
    public Task<ApiResult<IReadOnlyList<MoneyAccountDto>>> GetAccountsAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<MoneyAccountDto>>("/api/v1/money-accounts", ct);

    public Task<ApiResult<IReadOnlyList<CashierShiftDto>>> GetShiftsAsync(bool? openOnly = null, CancellationToken ct = default)
    {
        var qs = openOnly.HasValue ? $"?openOnly={openOnly.Value}" : "";
        return api.GetAsync<IReadOnlyList<CashierShiftDto>>($"/api/v1/cashier-shifts{qs}", ct);
    }

    public Task<ApiResult<ExpensePageDto>> GetExpensesAsync(int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        api.GetAsync<ExpensePageDto>($"/api/v1/expenses?page={page}&pageSize={pageSize}", ct);
}
