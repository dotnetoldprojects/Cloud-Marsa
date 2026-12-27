using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Fleet.Models;

namespace Marsa.Client.Features.Fleet.Services;

public sealed class FleetService(IApiClient api)
{
    public Task<ApiResult<AssetPageDto>> GetAssetsAsync(
        int page = 1, int pageSize = 20, byte? status = null, int? departmentId = null,
        CancellationToken ct = default)
    {
        var qs = $"?page={page}&pageSize={pageSize}";
        if (status.HasValue)      qs += $"&status={status}";
        if (departmentId.HasValue) qs += $"&departmentId={departmentId}";
        return api.GetAsync<AssetPageDto>($"/api/v1/assets{qs}", ct);
    }
}
