using Marina.SharedKernel;

namespace Marina.Modules.Finance.Contracts;

/// <summary>Public contract surface of the Finance module. Other modules may only reference this project.</summary>
public static class FinanceContracts
{
    public const string ModuleName = "Finance";
}

// ------------------------------------------------------------ Cross-module billing service

public sealed record CreateInvoiceLineInternalRequest(
    byte LineKind, // 1 trip, 2 rental, 3 mooring, 4 service item, 5 overtime, 6 booking cancellation fee
    int? TicketId,
    int? RentalId,
    int? ServiceItemId,
    int? PriceListItemId,
    int? DurationMinutes,
    DateTime? PeriodFrom,
    DateTime? PeriodTo,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    int? DiscountProgramId,
    decimal DiscountAmount,
    int? TaxRateId,
    decimal VatPercent,
    bool PricesIncludeTax);

public sealed record CreateInvoiceInternalRequest(
    int DepartmentId,
    int? CustomerId,
    int? MooringContractId,
    string? Notes,
    IReadOnlyList<CreateInvoiceLineInternalRequest> Lines);

public sealed record IssuedInvoiceLineDto(
    int Id,
    decimal NetAmount,
    decimal VatAmount,
    decimal LineTotal);

public sealed record IssuedInvoiceResultDto(
    int InvoiceId,
    int InvoiceNo,
    decimal NetTotal,
    decimal DiscountTotal,
    decimal VatTotal,
    decimal GrandTotal,
    IReadOnlyList<IssuedInvoiceLineDto> Lines);

public sealed record RecordCommissionInternalRequest(
    int InvoiceLineId,
    byte RecipientKind, // 1 cashier internal, 2 cashier external, 3 driver
    int? UserId,
    int? DriverId,
    int? RuleId,
    byte CalcMethod, // 1 percent of net, 2 fixed amount
    decimal RuleValue,
    decimal BaseAmount,
    decimal CommissionAmount);

public sealed record RecordRevenueShareInternalRequest(
    int InvoiceLineId,
    int OwnerId,
    int? RuleId,
    decimal OwnershipPercent,
    decimal MarinaSharePercent,
    decimal BaseAmount,
    decimal ShareAmount);

public interface IBillingService
{
    Task<Result<IssuedInvoiceResultDto>> CreateAndIssueInvoiceAsync(
        int actorUserId,
        CreateInvoiceInternalRequest request,
        CancellationToken ct = default);

    Task<Result<IssuedInvoiceLineDto>> AddLineToInvoiceAsync(
        int actorUserId,
        int invoiceId,
        CreateInvoiceLineInternalRequest line,
        CancellationToken ct = default);

    Task<Result<bool>> ReverseTicketBillingAsync(
        int actorUserId,
        int ticketId,
        string reason,
        CancellationToken ct = default);

    Task LinkTicketToLinesAsync(int ticketId, IReadOnlyList<int> lineIds, CancellationToken ct = default);

    Task RecordCommissionAsync(RecordCommissionInternalRequest request, CancellationToken ct = default);

    Task RecordRevenueShareAsync(RecordRevenueShareInternalRequest request, CancellationToken ct = default);

    Task<bool> BookingHasConfirmedPaymentAsync(int bookingId, CancellationToken ct = default);
}

// ------------------------------------------------------------ Payment methods

public sealed record PaymentMethodDto(
    int Id,
    string Code,
    string NameAr,
    byte Kind,
    bool RequiresReference,
    bool IsActive);

// ------------------------------------------------------------ Money accounts

public sealed record MoneyAccountDto(
    int Id,
    byte AccountType,
    string NameAr,
    string CurrencyCode,
    int? DepartmentId,
    int? OwnerUserId,
    string? BankName,
    string? Iban,
    decimal OpeningBalance,
    decimal CurrentBalance,
    bool IsActive);

public sealed record CreateMoneyAccountRequest(
    byte AccountType,
    string NameAr,
    string? CurrencyCode,
    int? DepartmentId,
    int? OwnerUserId,
    string? BankName,
    string? Iban,
    decimal? OpeningBalance,
    bool? IsActive);

public sealed record UpdateMoneyAccountRequest(
    string NameAr,
    int? DepartmentId,
    int? OwnerUserId,
    string? BankName,
    string? Iban,
    bool IsActive);

public sealed record TransferMoneyRequest(
    int FromAccountId,
    int ToAccountId,
    decimal Amount,
    string? Description);

// ------------------------------------------------------------ Cashier shifts

public sealed record CashierShiftDto(
    int Id,
    int UserId,
    int MoneyAccountId,
    DateTime StartedAt,
    DateTime? ClosedAt,
    decimal OpeningCash,
    decimal? ClosingCashCounted,
    string? Notes,
    bool IsOpen);

public sealed record OpenCashierShiftRequest(
    int MoneyAccountId,
    decimal OpeningCash,
    string? Notes);

public sealed record CloseCashierShiftRequest(
    decimal ClosingCashCounted,
    string? Notes);

// ------------------------------------------------------------ Invoices

public sealed record InvoiceLineDto(
    int Id,
    int InvoiceId,
    byte LineKind,
    int? TicketId,
    int? RentalId,
    int? ServiceItemId,
    int? PriceListItemId,
    int? DurationMinutes,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    int? DiscountProgramId,
    decimal DiscountAmount,
    decimal NetAmount,
    int? TaxRateId,
    decimal VatPercent,
    decimal VatAmount,
    decimal LineTotal);

public sealed record InvoiceDto(
    int Id,
    int InvoiceNo,
    byte InvoiceType,
    int? OriginalInvoiceId,
    int? MooringContractId,
    int DepartmentId,
    int? CustomerId,
    DateTime IssuedAt,
    byte Status,
    decimal NetTotal,
    decimal DiscountTotal,
    decimal VatTotal,
    decimal GrandTotal,
    decimal PaidTotal,
    decimal OutstandingAmount,
    string? Notes,
    DateTime CreatedAt,
    int? CreatedBy,
    IReadOnlyList<InvoiceLineDto> Lines);

public sealed record InvoicePageDto(
    IReadOnlyList<InvoiceDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateInvoiceLineRequest(
    byte LineKind,
    int? ServiceItemId,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    int? DiscountProgramId,
    decimal? DiscountAmount,
    int? TaxRateId);

public sealed record CreateInvoiceRequest(
    int DepartmentId,
    int? CustomerId,
    int? MooringContractId,
    string? Notes,
    IReadOnlyList<CreateInvoiceLineRequest> Lines);

public sealed record VoidInvoiceRequest(string Reason);

// ------------------------------------------------------------ Payments

public sealed record PaymentDto(
    int Id,
    int? InvoiceId,
    int? BookingId,
    int PaymentMethodId,
    string PaymentMethodNameAr,
    decimal Amount,
    DateTime PaidAt,
    string? ReferenceNo,
    int? MoneyAccountId,
    int? ShiftId,
    int? ReceivedBy,
    byte Status,
    string? Notes);

public sealed record PaymentPageDto(
    IReadOnlyList<PaymentDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreatePaymentRequest(
    int? InvoiceId,
    int? BookingId,
    int PaymentMethodId,
    decimal Amount,
    string? ReferenceNo,
    int? MoneyAccountId,
    int? ShiftId,
    byte? Status,
    string? Notes);

public sealed record RefundPaymentRequest(
    decimal Amount,
    int PaymentMethodId,
    int MoneyAccountId,
    int? ShiftId,
    string? ReferenceNo,
    string? Notes);

// ------------------------------------------------------------ Money transactions

public sealed record MoneyTransactionDto(
    long Id,
    int MoneyAccountId,
    decimal Amount,
    byte TransactionType,
    int? PaymentId,
    int? ExpensePaymentId,
    int? ProviderSettlementId,
    Guid? TransferGroupId,
    string? Description,
    DateTime OccurredAt,
    int? CreatedBy);

public sealed record MoneyTransactionPageDto(
    IReadOnlyList<MoneyTransactionDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateMoneyTransactionRequest(
    int MoneyAccountId,
    decimal Amount,
    byte TransactionType,
    string Description);

// ------------------------------------------------------------ Provider settlements

public sealed record ProviderSettlementDto(
    int Id,
    int PaymentMethodId,
    int FromAccountId,
    int ToBankAccountId,
    decimal GrossAmount,
    decimal FeeAmount,
    decimal NetAmount,
    DateTime SettledOn,
    string? ReferenceNo,
    string? Notes);

public sealed record ProviderSettlementPageDto(
    IReadOnlyList<ProviderSettlementDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateProviderSettlementRequest(
    int PaymentMethodId,
    int FromAccountId,
    int ToBankAccountId,
    decimal FeeAmount,
    DateTime? SettledOn,
    string? ReferenceNo,
    string? Notes,
    IReadOnlyList<int> PaymentIds);

// ------------------------------------------------------------ Expense categories & Expenses

public sealed record ExpenseCategoryDto(
    int Id,
    int? ParentId,
    string Code,
    string NameAr,
    bool IsActive);

public sealed record CreateExpenseCategoryRequest(
    int? ParentId,
    string Code,
    string NameAr,
    bool? IsActive);

public sealed record UpdateExpenseCategoryRequest(
    int? ParentId,
    string Code,
    string NameAr,
    bool IsActive);

public sealed record ExpenseDto(
    int Id,
    int ExpenseNo,
    int CategoryId,
    int? SupplierId,
    int? DepartmentId,
    int? AssetId,
    int? MaintenanceId,
    DateTime ExpenseDate,
    string Description,
    string? SupplierInvoiceNo,
    decimal NetAmount,
    int? TaxRateId,
    decimal VatPercent,
    decimal VatAmount,
    decimal TotalAmount,
    bool IsValidTaxInvoice,
    byte Status,
    int? ApprovedBy,
    DateTime? ApprovedAt,
    DateTime CreatedAt,
    int? CreatedBy);

public sealed record ExpensePageDto(
    IReadOnlyList<ExpenseDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateExpenseRequest(
    int CategoryId,
    int? SupplierId,
    int? DepartmentId,
    int? AssetId,
    int? MaintenanceId,
    DateTime? ExpenseDate,
    string Description,
    string? SupplierInvoiceNo,
    decimal NetAmount,
    int? TaxRateId,
    bool? IsValidTaxInvoice);

public sealed record UpdateExpenseRequest(
    int CategoryId,
    int? SupplierId,
    int? DepartmentId,
    int? AssetId,
    int? MaintenanceId,
    DateTime ExpenseDate,
    string Description,
    string? SupplierInvoiceNo,
    decimal NetAmount,
    int? TaxRateId,
    bool IsValidTaxInvoice);

public sealed record PayExpenseRequest(
    int PaymentMethodId,
    int MoneyAccountId,
    decimal Amount,
    int? ShiftId,
    string? ReferenceNo);

// ------------------------------------------------------------ Ledgers & Payouts

public sealed record CommissionLedgerDto(
    long Id,
    int InvoiceLineId,
    byte RecipientKind,
    int? UserId,
    int? DriverId,
    byte CalcMethod,
    decimal RuleValue,
    decimal BaseAmount,
    decimal CommissionAmount,
    byte EntryType,
    long? ReversedEntryId,
    DateTime CreatedAt);

public sealed record RevenueShareLedgerDto(
    long Id,
    int InvoiceLineId,
    int OwnerId,
    decimal OwnershipPercent,
    decimal MarinaSharePercent,
    decimal BaseAmount,
    decimal ShareAmount,
    byte EntryType,
    long? ReversedEntryId,
    DateTime CreatedAt);

public sealed record OwnerPayoutDto(
    int Id,
    int OwnerId,
    int MoneyAccountId,
    int PaymentMethodId,
    decimal Amount,
    DateTime PaidAt,
    string? ReferenceNo,
    string? Notes,
    int? CreatedBy,
    DateTime CreatedAt);

public sealed record CreateOwnerPayoutRequest(
    int OwnerId,
    int MoneyAccountId,
    int PaymentMethodId,
    int? ShiftId,
    string? ReferenceNo,
    string? Notes,
    IReadOnlyList<long> RevenueShareLedgerIds);

public sealed record CommissionPayoutDto(
    int Id,
    byte RecipientKind,
    int? UserId,
    int? DriverId,
    int MoneyAccountId,
    int PaymentMethodId,
    decimal Amount,
    DateTime PaidAt,
    string? ReferenceNo,
    string? Notes,
    int? CreatedBy,
    DateTime CreatedAt);

public sealed record CreateCommissionPayoutRequest(
    byte RecipientKind,
    int? UserId,
    int? DriverId,
    int MoneyAccountId,
    int PaymentMethodId,
    int? ShiftId,
    string? ReferenceNo,
    string? Notes,
    IReadOnlyList<long> CommissionLedgerIds);
