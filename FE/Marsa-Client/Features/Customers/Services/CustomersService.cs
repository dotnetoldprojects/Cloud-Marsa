using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Customers.Models;

namespace Marsa.Client.Features.Customers.Services;

public sealed class CustomersService(IApiClient api)
{
    public Task<ApiResult<CustomerPageDto>> GetCustomersAsync(int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        api.GetAsync<CustomerPageDto>($"/api/v1/customers?page={page}&pageSize={pageSize}", ct);
}
