using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Bookings.Models;

namespace Marsa.Client.Features.Bookings.Services;

public sealed class BookingsService(IApiClient api)
{
    public Task<ApiResult<BookingPageDto>> GetBookingsAsync(int page = 1, int pageSize = 20, byte? status = null, CancellationToken ct = default)
    {
        var qs = $"?page={page}&pageSize={pageSize}";
        if (status.HasValue) qs += $"&status={status}";
        return api.GetAsync<BookingPageDto>($"/api/v1/bookings{qs}", ct);
    }

    public Task<ApiResult<BookingDto>> CreateAsync(CreateBookingRequest request, CancellationToken ct = default) =>
        api.PostAsync<BookingDto>("/api/v1/bookings", request, ct);

    public Task<ApiResult<BookingDto>> ConfirmAsync(int id, CancellationToken ct = default) =>
        api.PostAsync<BookingDto>($"/api/v1/bookings/{id}/confirm", null, ct);

    public Task<ApiResult<BookingDto>> CancelAsync(int id, string reason, CancellationToken ct = default) =>
        api.PostAsync<BookingDto>($"/api/v1/bookings/{id}/cancel", new { Reason = reason }, ct);
}
