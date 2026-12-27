namespace Marsa.Client.Features.Payments.Models;

public sealed record InvoiceDto(
    int Id, int InvoiceNo, byte InvoiceType, int DepartmentId, int? CustomerId,
    DateTime IssuedAt, byte Status, decimal NetTotal, decimal DiscountTotal,
    decimal VatTotal, decimal GrandTotal, decimal PaidTotal, decimal OutstandingAmount, string? Notes);

public sealed record InvoicePageDto(IReadOnlyList<InvoiceDto> Items, int Page, int PageSize, int Total);

public sealed record PaymentDto(
    int Id, int? InvoiceId, int PaymentMethodId, string PaymentMethodNameAr,
    decimal Amount, DateTime PaidAt, string? ReferenceNo, byte Status);

public sealed record PaymentPageDto(IReadOnlyList<PaymentDto> Items, int Page, int PageSize, int Total);

public sealed record CreatePaymentRequest(
    int? InvoiceId, int PaymentMethodId, decimal Amount,
    string? ReferenceNo, int? MoneyAccountId, int? ShiftId, string? Notes);
