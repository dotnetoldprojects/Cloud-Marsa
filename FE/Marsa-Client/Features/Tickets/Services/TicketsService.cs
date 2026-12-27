using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Tickets.Models;

namespace Marsa.Client.Features.Tickets.Services;

public sealed class TicketsService(IApiClient api)
{
    public Task<ApiResult<TicketPageDto>> GetTicketsAsync(
        int page = 1, int pageSize = 20,
        int? assetId = null, int? customerId = null, byte? status = null,
        CancellationToken ct = default)
    {
        var qs = $"?page={page}&pageSize={pageSize}";
        if (assetId.HasValue)   qs += $"&assetId={assetId}";
        if (customerId.HasValue) qs += $"&customerId={customerId}";
        if (status.HasValue)    qs += $"&status={status}";
        return api.GetAsync<TicketPageDto>($"/api/v1/tickets{qs}", ct);
    }

    public Task<ApiResult<TicketDto>> GetByIdAsync(int id, CancellationToken ct = default) =>
        api.GetAsync<TicketDto>($"/api/v1/tickets/{id}", ct);

    public Task<ApiResult<TicketDto>> CreateAsync(CreateTicketRequest request, CancellationToken ct = default) =>
        api.PostAsync<TicketDto>("/api/v1/tickets", request, ct);

    public Task<ApiResult<TicketDto>> StartAsync(int id, CancellationToken ct = default) =>
        api.PostAsync<TicketDto>($"/api/v1/tickets/{id}/start", null, ct);

    public Task<ApiResult<TicketDto>> CompleteAsync(int id, CompleteTicketRequest request, CancellationToken ct = default) =>
        api.PostAsync<TicketDto>($"/api/v1/tickets/{id}/complete", request, ct);

    public Task<ApiResult<TicketDto>> CancelAsync(int id, CancelTicketRequest request, CancellationToken ct = default) =>
        api.PostAsync<TicketDto>($"/api/v1/tickets/{id}/cancel", request, ct);
}
