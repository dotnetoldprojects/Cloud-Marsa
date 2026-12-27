using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Pricing.Models;

namespace Marsa.Client.Features.Pricing.Services;

public sealed class PricingService(IApiClient api)
{
    public Task<ApiResult<DurationPageDto>> GetDurationsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        api.GetAsync<DurationPageDto>($"/api/v1/durations?page={page}&pageSize={pageSize}", ct);

    public Task<ApiResult<PriceListItemPageDto>> GetPriceListItemsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        api.GetAsync<PriceListItemPageDto>($"/api/v1/price-list-items?page={page}&pageSize={pageSize}", ct);

    public Task<ApiResult<CommissionRulePageDto>> GetCommissionRulesAsync(int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        api.GetAsync<CommissionRulePageDto>($"/api/v1/commission-rules?page={page}&pageSize={pageSize}", ct);

    public Task<ApiResult<DiscountProgramPageDto>> GetDiscountProgramsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        api.GetAsync<DiscountProgramPageDto>($"/api/v1/discount-programs?page={page}&pageSize={pageSize}", ct);
}
