using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Payments.Models;

namespace Marsa.Client.Features.Payments.Services;

public sealed class PaymentsService(IApiClient api)
{
    public Task<ApiResult<InvoicePageDto>> GetInvoicesAsync(int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        api.GetAsync<InvoicePageDto>($"/api/v1/invoices?page={page}&pageSize={pageSize}", ct);

    public Task<ApiResult<PaymentPageDto>> GetPaymentsAsync(int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        api.GetAsync<PaymentPageDto>($"/api/v1/payments?page={page}&pageSize={pageSize}", ct);

    public Task<ApiResult<PaymentDto>> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default) =>
        api.PostAsync<PaymentDto>("/api/v1/payments", request, ct);
}
